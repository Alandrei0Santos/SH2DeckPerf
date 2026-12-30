"""Cross-platform backend for SH2DeckPerf v1.0.0 installer."""

from __future__ import annotations

import glob
import os
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import time
import traceback
import urllib.request
import zipfile
from typing import Callable

APP_ID = "1777620"
LAUNCH_OPT_FULL = 'WINEDLLOVERRIDES="winhttp=n,b" %command%'
LAUNCH_OPT_ESCAPED = r'WINEDLLOVERRIDES=\"winhttp=n,b\" %command%'
BEPINEX_URL = "https://builds.bepinex.dev/projects/bepinex_be/794/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794%2B54792c7.zip"

ProgressFn = Callable[[str, int], None]


def get_assets_dir() -> str:
    if getattr(sys, "frozen", False) and hasattr(sys, "_MEIPASS"):
        p = os.path.join(sys._MEIPASS, "assets")
        if os.path.isdir(p):
            return p
    here = os.path.dirname(os.path.abspath(__file__))
    candidates = [
        os.path.normpath(os.path.join(here, "..", "assets")),
        os.path.normpath(os.path.join(here, "assets")),
    ]
    for c in candidates:
        if os.path.isfile(os.path.join(c, "SH2DeckPerf.dll")):
            return c
    return candidates[0]


def is_valid_game_dir(path: str | None) -> bool:
    if not path:
        return False
    d = path.strip()
    return (
        os.path.isfile(os.path.join(d, "SOUL HACKERS2.exe"))
        and os.path.isdir(os.path.join(d, "SOUL HACKERS2_Data", "StreamingAssets", "win"))
    )


def is_mod_installed(path: str) -> bool:
    return os.path.isfile(os.path.join(path, "BepInEx", "plugins", "SH2DeckPerf.dll"))


def detect_game_dir() -> str:
    candidates: list[str] = []
    vdf_paths: list[str] = []

    if sys.platform == "win32":
        candidates.extend([
            r"C:\Program Files (x86)\Steam\steamapps\common\SOUL HACKERS2",
            r"C:\SteamLibrary\steamapps\common\SOUL HACKERS2",
            r"D:\SteamLibrary\steamapps\common\SOUL HACKERS2",
            r"E:\SteamLibrary\steamapps\common\SOUL HACKERS2",
        ])
        vdf_paths.append(r"C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf")
    else:
        home = os.path.expanduser("~")
        if home:
            candidates.extend([
                os.path.join(home, ".local/share/Steam/steamapps/common/SOUL HACKERS2"),
                os.path.join(home, ".steam/steam/steamapps/common/SOUL HACKERS2"),
            ])
            vdf_paths.extend([
                os.path.join(home, ".local/share/Steam/steamapps/libraryfolders.vdf"),
                os.path.join(home, ".steam/steam/steamapps/libraryfolders.vdf"),
            ])
        candidates.extend(sorted(glob.glob("/run/media/*/steamapps/common/SOUL HACKERS2")))
        candidates.extend(sorted(glob.glob("/run/media/*/*/steamapps/common/SOUL HACKERS2")))

    re_path = re.compile(r'"path"\s+"([^"]+)"')
    for vdf in vdf_paths:
        if not os.path.isfile(vdf):
            continue
        try:
            raw = open(vdf, "r", encoding="utf-8", errors="ignore").read()
            for m in re_path.finditer(raw):
                lib = m.group(1).replace("\\\\", "\\")
                candidates.append(os.path.join(lib, "steamapps", "common", "SOUL HACKERS2"))
        except OSError:
            pass

    for c in candidates:
        if is_valid_game_dir(c):
            return c
    return ""


def _find_localconfig_vdfs() -> list[str]:
    home = os.path.expanduser("~")
    if not home:
        return []
    pats = [
        os.path.join(home, ".local/share/Steam/userdata/*/config/localconfig.vdf"),
        os.path.join(home, ".steam/steam/userdata/*/config/localconfig.vdf"),
    ]
    seen: set[str] = set()
    out: list[str] = []
    for pat in pats:
        for m in glob.glob(pat):
            rp = os.path.realpath(m)
            if rp not in seen:
                seen.add(rp)
                out.append(rp)
    return out


def _shutdown_steam_if_running(emit: ProgressFn) -> None:
    if subprocess.call(["pgrep", "-x", "steam"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL) != 0:
        return
    emit("Closing Steam briefly to save Launch Options...", 92)
    subprocess.call(["steam", "-shutdown"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    for _ in range(20):
        time.sleep(0.5)
        if subprocess.call(["pgrep", "-x", "steam"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL) != 0:
            return


def _find_app_block_span(text: str, app_id: str) -> tuple[int, int, str] | None:
    m = re.search(rf'(?m)^(\t+)"{re.escape(app_id)}"\s*\r?\n\t+\{{', text)
    if not m:
        return None
    indent = m.group(1)
    open_idx = text.find("{", m.start())
    if open_idx == -1:
        return None
    depth = 0
    for i in range(open_idx, len(text)):
        if text[i] == "{":
            depth += 1
        elif text[i] == "}":
            depth -= 1
            if depth == 0:
                return open_idx, i, indent
    return None


def patch_steam_launch_options(remove: bool, emit: ProgressFn) -> str:
    if sys.platform == "win32":
        return "✓ No extra Steam setup needed on Windows!"

    vdfs = _find_localconfig_vdfs()
    if not vdfs:
        return "[LaunchOptions] No Steam localconfig.vdf found — add manually in Steam."

    _shutdown_steam_if_running(emit)

    re_lo = re.compile(r'(?m)^(\t+)"LaunchOptions"\t\t"(.*)"\r?$')
    re_clean = re.compile(r'WINEDLLOVERRIDES=\\"winhttp=n,b\\"\s*')
    updated = 0
    already = 0

    for vdf in vdfs:
        try:
            raw = open(vdf, "r", encoding="utf-8", errors="ignore").read()
        except OSError:
            continue
        span = _find_app_block_span(raw, APP_ID)
        if not span:
            continue
        open_idx, close_idx, indent = span
        block = raw[open_idx:close_idx + 1]
        m = re_lo.search(block)

        if remove:
            if not m or "winhttp=n,b" not in m.group(2):
                continue
            cleaned = re_clean.sub("", m.group(2)).replace('WINEDLLOVERRIDES="winhttp=n,b"', "").strip()
            if not cleaned or cleaned == "%command%":
                new_block = block[:m.start()] + block[m.end():]
            else:
                new_line = f'{m.group(1)}"LaunchOptions"\t\t"{cleaned}"'
                new_block = block[:m.start()] + new_line + block[m.end():]
        else:
            if m and "winhttp=n,b" in m.group(2):
                already += 1
                continue
            if m:
                existing = m.group(2)
                if "%command%" in existing:
                    new_val = rf'WINEDLLOVERRIDES=\"winhttp=n,b\" {existing}'
                else:
                    new_val = rf'WINEDLLOVERRIDES=\"winhttp=n,b\" %command% {existing}'
                new_line = f'{m.group(1)}"LaunchOptions"\t\t"{new_val}"'
                new_block = block[:m.start()] + new_line + block[m.end():]
            else:
                ins = f'{indent}\t"LaunchOptions"\t\t"{LAUNCH_OPT_ESCAPED}"\n{indent}}}'
                new_block = block[:-1].rstrip(" \t") + ins

        bak = vdf + ".sh2deckperf.bak"
        if not os.path.exists(bak):
            shutil.copy2(vdf, bak)
        tmp = vdf + ".tmp"
        with open(tmp, "w", encoding="utf-8") as f:
            f.write(raw[:open_idx] + new_block + raw[close_idx + 1:])
        os.replace(tmp, vdf)
        updated += 1

    if remove:
        return f"[LaunchOptions] Cleaned {updated} Steam profile(s)."
    if updated > 0:
        return "✓ Steam Launch Options set up automatically!"
    if already > 0:
        return "✓ Steam Launch Options are already set up!"
    return "[LaunchOptions] AppID 1777620 not found in localconfig.vdf — add manually in Steam."


def download_and_unzip_bepinex(game_dir: str) -> None:
    if (
        os.path.isfile(os.path.join(game_dir, "winhttp.dll"))
        and os.path.isfile(os.path.join(game_dir, "BepInEx", "core", "BepInEx.Unity.IL2CPP.dll"))
    ):
        return

    fd, tmp_zip = tempfile.mkstemp(prefix="bepinex-", suffix=".zip")
    os.close(fd)
    try:
        req = urllib.request.Request(
            BEPINEX_URL,
            headers={"User-Agent": "Mozilla/5.0 (compatible; SH2DeckPerf-Installer/1.0)"},
        )
        with urllib.request.urlopen(req, timeout=120) as resp, open(tmp_zip, "wb") as out:
            shutil.copyfileobj(resp, out)
        game_real = os.path.realpath(game_dir) + os.sep
        with zipfile.ZipFile(tmp_zip, "r") as zf:
            for member in zf.infolist():
                dst = os.path.realpath(os.path.join(game_dir, member.filename))
                if not dst.startswith(game_real):
                    continue
                if member.is_dir():
                    os.makedirs(dst, exist_ok=True)
                else:
                    os.makedirs(os.path.dirname(dst), exist_ok=True)
                    with zf.open(member) as src, open(dst, "wb") as out:
                        shutil.copyfileobj(src, out)
    finally:
        if os.path.exists(tmp_zip):
            os.remove(tmp_zip)


def _get_cache_root() -> str:
    if sys.platform == "win32":
        return os.environ.get("LOCALAPPDATA") or tempfile.gettempdir()
    return os.environ.get("XDG_CACHE_HOME") or os.path.join(os.path.expanduser("~"), ".cache")


def _find_or_install_uv(emit: ProgressFn) -> str | None:
    exe_name = "uv.exe" if sys.platform == "win32" else "uv"
    cache_bin = os.path.join(_get_cache_root(), "sh2deckperf", "bin")
    candidates = [
        shutil.which("uv"),
        os.path.join(os.path.expanduser("~"), ".local", "bin", exe_name),
        os.path.join(os.path.expanduser("~"), ".cargo", "bin", exe_name),
        os.path.join(cache_bin, exe_name),
    ]
    for c in candidates:
        if c and os.path.isfile(c):
            return c

    if not (sys.version_info >= (3, 14) or getattr(sys, "frozen", False)):
        return None

    emit("[..] Downloading helper tool (uv) for Python 3.12 compatibility...", 16)
    os.makedirs(cache_bin, exist_ok=True)
    dst_uv = os.path.join(cache_bin, exe_name)
    if sys.platform == "win32":
        url = "https://github.com/astral-sh/uv/releases/latest/download/uv-x86_64-pc-windows-msvc.zip"
        fd, tmp_arc = tempfile.mkstemp(prefix="uv-", suffix=".zip")
        os.close(fd)
        try:
            urllib.request.urlretrieve(url, tmp_arc)
            with zipfile.ZipFile(tmp_arc, "r") as zf:
                for m in zf.infolist():
                    if os.path.basename(m.filename).lower() == "uv.exe":
                        with zf.open(m) as src, open(dst_uv, "wb") as out:
                            shutil.copyfileobj(src, out)
                        return dst_uv
        finally:
            if os.path.exists(tmp_arc):
                os.remove(tmp_arc)
    else:
        url = "https://github.com/astral-sh/uv/releases/latest/download/uv-x86_64-unknown-linux-gnu.tar.gz"
        fd, tmp_arc = tempfile.mkstemp(prefix="uv-", suffix=".tar.gz")
        os.close(fd)
        try:
            urllib.request.urlretrieve(url, tmp_arc)
            with tarfile.open(tmp_arc, "r:gz") as tf:
                for m in tf.getmembers():
                    if m.isfile() and os.path.basename(m.name) == "uv":
                        src = tf.extractfile(m)
                        if src is not None:
                            with src, open(dst_uv, "wb") as out:
                                shutil.copyfileobj(src, out)
                            os.chmod(dst_uv, 0o755)
                            return dst_uv
        finally:
            if os.path.exists(tmp_arc):
                os.remove(tmp_arc)
    return None


def _build_patcher_cmd(patcher_py: str, args: list[str], emit: ProgressFn) -> list[str]:
    if getattr(sys, "frozen", False):
        return [sys.executable, "--run-patcher", *args]

    uv = _find_or_install_uv(emit)
    if uv:
        return [uv, "run", "--python", "3.12", "--with", "UnityPy", "--with", "Pillow", "python", patcher_py, *args]

    py_name = "python" if sys.platform == "win32" else "python3"
    cache_root = _get_cache_root()
    venv = os.path.join(cache_root, "sh2deckperf", "venv")
    if sys.platform == "win32":
        vpy = os.path.join(venv, "Scripts", "python.exe")
        vpip = os.path.join(venv, "Scripts", "pip.exe")
    else:
        vpy = os.path.join(venv, "bin", "python3")
        vpip = os.path.join(venv, "bin", "pip")

    if not os.path.isfile(vpy):
        emit("[..] Creating local Python venv for AssetBundle patcher...", 16)
        subprocess.run([py_name, "-m", "venv", venv], check=True)

    chk = subprocess.run([vpy, "-c", "import UnityPy, PIL"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    if chk.returncode != 0:
        emit("[..] Installing UnityPy & Pillow into local venv...", 18)
        subprocess.run([vpip, "install", "--quiet", "--upgrade", "UnityPy", "Pillow"], check=True)

    return [vpy, patcher_py, *args]


def get_log_file_path() -> str:
    log_dir = os.path.join(_get_cache_root(), "sh2deckperf")
    os.makedirs(log_dir, exist_ok=True)
    return os.path.join(log_dir, "installer.log")


def open_log_file() -> None:
    path = get_log_file_path()
    if not os.path.isfile(path):
        return
    if sys.platform == "win32":
        os.startfile(path)  # type: ignore[attr-defined]
    else:
        subprocess.Popen(["xdg-open", path], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def _make_logged_emitter(emit: ProgressFn) -> tuple[ProgressFn, Callable[[str], None]]:
    log_path = get_log_file_path()
    fh = open(log_path, "w", encoding="utf-8")
    fh.write(f"=== SH2DeckPerf Installer Log ({time.strftime('%Y-%m-%d %H:%M:%S')}) ===\n")
    fh.flush()

    def _write_only(msg: str) -> None:
        try:
            fh.write(f"[{time.strftime('%H:%M:%S')}] {msg}\n")
            fh.flush()
        except OSError:
            pass

    def _logged(msg: str, pct: int) -> None:
        _write_only(f"[{pct}%] {msg}" if pct >= 0 else msg)
        emit(msg, pct)

    return _logged, _write_only


def _run_streaming(cmd: list[str], emit: ProgressFn) -> None:
    creationflags = subprocess.CREATE_NO_WINDOW if sys.platform == "win32" else 0
    proc = subprocess.Popen(
        cmd,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
        bufsize=1,
        creationflags=creationflags,
    )
    assert proc.stdout is not None
    tail: list[str] = []
    for raw in proc.stdout:
        line = raw.strip()
        if not line:
            continue
        if line.startswith("PROGRESS:"):
            parts = line.split(":", 2)
            if len(parts) == 3:
                try:
                    pct = int(parts[1])
                except ValueError:
                    pct = -1
                emit(parts[2], pct)
                continue
        tail.append(line)
        if len(tail) > 5:
            tail.pop(0)
        emit(line, -1)
    rc = proc.wait()
    if rc != 0:
        detail = f"signal {-rc}" if rc < 0 else f"code {rc}"
        suffix = f" Last output: {tail[-1]}" if tail else ""
        raise RuntimeError(f"Patcher exited with {detail}.{suffix}")


def run_install(
    game_dir: str,
    core: bool,
    ui: bool,
    dumpy: bool,
    launch_opt: bool,
    emit: ProgressFn,
) -> str:
    log_emit, write_log = _make_logged_emitter(emit)
    try:
        if not is_valid_game_dir(game_dir):
            raise ValueError("Invalid Soul Hackers 2 folder.")

        assets = get_assets_dir()
        log_emit("[OK] Verified SOUL HACKERS2.exe & StreamingAssets/win", 5)

        if core:
            log_emit("[..] Ensuring BepInEx 6 (IL2CPP) is installed...", 10)
            download_and_unzip_bepinex(game_dir)
            plugins_dir = os.path.join(game_dir, "BepInEx", "plugins")
            os.makedirs(plugins_dir, exist_ok=True)
            shutil.copy2(os.path.join(assets, "SH2DeckPerf.dll"), os.path.join(plugins_dir, "SH2DeckPerf.dll"))
            log_emit("[OK] Installed SH2DeckPerf.dll v1.0.0", 15)

        if ui or dumpy:
            pargs = ["--game-dir", game_dir, "--data-dir", assets]
            if ui:
                pargs.append("--ui-mipmaps")
            if dumpy:
                pargs.append("--dumpy-ringo")
            patcher_py = os.path.join(os.path.dirname(os.path.abspath(__file__)), "patch_all.py")
            cmd = _build_patcher_cmd(patcher_py, pargs, log_emit)
            write_log(f"Running command: {cmd}")
            _run_streaming(cmd, log_emit)

        status = "✓ Installation complete!"
        if launch_opt:
            status = patch_steam_launch_options(False, log_emit)
            log_emit(status, 96)
        log_emit("[DONE] Installation finished cleanly!", 100)
        return status
    except Exception:
        write_log(traceback.format_exc())
        raise


def run_uninstall(game_dir: str, remove_bepinex: bool, emit: ProgressFn) -> str:
    log_emit, write_log = _make_logged_emitter(emit)
    try:
        if not is_valid_game_dir(game_dir):
            raise ValueError("Invalid Soul Hackers 2 folder.")

        streaming_win = os.path.join(game_dir, "SOUL HACKERS2_Data", "StreamingAssets", "win")
        backup_root = os.path.join(game_dir, "SH2DeckPerf_backups", "ui")
        log_emit("[..] Restoring original files & removing SH2DeckPerf...", 25)

        restored = 0
        if os.path.isdir(backup_root):
            for root, _, files in os.walk(backup_root):
                for fn in files:
                    if not fn.endswith(".og"):
                        continue
                    bpath = os.path.join(root, fn)
                    rel = os.path.relpath(bpath, backup_root)[:-3]
                    dst = os.path.join(streaming_win, rel)
                    os.makedirs(os.path.dirname(dst), exist_ok=True)
                    shutil.copy2(bpath, dst)
                    restored += 1
            log_emit(f"[OK] Restored {restored} UI bundle(s) from backup.", 60)

        for rel in (
            os.path.join("BepInEx", "plugins", "SH2DeckPerf.dll"),
            os.path.join("BepInEx", "plugins", "SH2DeckPerf_DumpyRingo"),
            "SH2DeckPerf_backups",
        ):
            target = os.path.join(game_dir, rel)
            if os.path.isdir(target):
                shutil.rmtree(target, ignore_errors=True)
            elif os.path.isfile(target):
                os.remove(target)
        log_emit("[OK] Removed SH2DeckPerf plugin files.", 80)

        if remove_bepinex:
            for item in ("BepInEx", "winhttp.dll", "doorstop_config.ini", "dotnet"):
                target = os.path.join(game_dir, item)
                if os.path.isdir(target):
                    shutil.rmtree(target, ignore_errors=True)
                elif os.path.isfile(target):
                    os.remove(target)
            log_emit("[OK] Removed BepInEx files.", 90)

        msg = patch_steam_launch_options(True, log_emit)
        log_emit(msg, 96)
        log_emit("[DONE] Soul Hackers 2 restored to original files!", 100)
        return "✓ Mod removed and original game files restored!"
    except Exception:
        write_log(traceback.format_exc())
        raise
