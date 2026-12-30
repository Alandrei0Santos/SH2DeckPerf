"""Build standalone SH2DeckPerf-Installer-Windows-x64.exe using PyInstaller on Windows."""

import os
import subprocess
import sys

ROOT_DIR = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def main() -> None:
    assets_dir = os.path.join(ROOT_DIR, "assets")
    entry = os.path.join(ROOT_DIR, "installer", "__main__.py")
    dist_dir = os.path.join(ROOT_DIR, "dist")
    os.makedirs(dist_dir, exist_ok=True)
    sep = ";" if os.name == "nt" else ":"

    cmd = [
        sys.executable,
        "-m",
        "PyInstaller",
        "--noconfirm",
        "--clean",
        "--onefile",
        "--windowed",
        "--name",
        "SH2DeckPerf-Installer-Windows-x64",
        "--distpath",
        dist_dir,
        "--paths",
        ROOT_DIR,
        "--exclude-module",
        "gi",
        "--exclude-module",
        "installer.ui_gtk",
        "--exclude-module",
        "UnityPy.UnityPyBoost",
        "--hidden-import",
        "installer.ui_tk",
        "--hidden-import",
        "installer.backend",
        "--hidden-import",
        "installer.patch_all",
        "--collect-all",
        "UnityPy",
        "--collect-all",
        "fmod_toolkit",
        "--collect-all",
        "astc_encoder",
        "--collect-all",
        "archspec",
        "--collect-submodules",
        "PIL",
        "--collect-binaries",
        "etcpak",
        "--collect-binaries",
        "texture2ddecoder",
        "--collect-binaries",
        "lz4",
        "--collect-binaries",
        "brotli",
        "--add-data",
        f"{assets_dir}{sep}assets",
        "--collect-submodules",
        "installer",
        entry,
    ]
    subprocess.run(cmd, cwd=ROOT_DIR, check=True)
    print(f"[+] Created Windows executable: {os.path.join(dist_dir, 'SH2DeckPerf-Installer-Windows-x64.exe')}")


if __name__ == "__main__":
    main()
