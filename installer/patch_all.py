#!/usr/bin/env python3
"""
SH2DeckPerf Unified Local Patcher & Uninstaller
Patches the user's own Soul Hackers 2 AssetBundles locally (0 copyrighted assets redistributed).
"""

import argparse
import concurrent.futures
import glob
import gzip
import json
import math
import os
import re
import shutil
import struct
import subprocess
import sys
# Disable UnityPyBoost C extension (refcount/heap corruption bug in UnityPy 1.26.x causes SIGSEGV)
sys.modules["UnityPy.UnityPyBoost"] = None
import time
from collections import defaultdict

APP_ID = "1777620"
LAUNCH_OPT_TOKEN = 'WINEDLLOVERRIDES="winhttp=n,b"'
LAUNCH_OPT_FULL = 'WINEDLLOVERRIDES="winhttp=n,b" %command%'
LAUNCH_OPT_VDF_ESCAPED = r'WINEDLLOVERRIDES=\"winhttp=n,b\" %command%'

FMT_SIZE = {
    0: 4, 1: 2, 2: 1, 3: 1, 4: 2, 5: 2,
    6: 1, 7: 1, 8: 2, 9: 2, 10: 4, 11: 4,
}

EXCLUDED_ANIM_SUBSTRS = ("combat", "walk", "run", "dash", "sitdown")
STANDING_EXACT = {"Idle", "Yes", "No", "TurnLeft", "TurnRight"}
STANDING_PREFIXES = ("Talk_", "WaistHand_", "Angry_", "Glad_", "Sad_", "CrossArms_")


def emit_progress(pct: int, msg: str) -> None:
    print(f"PROGRESS:{max(0, min(100, int(pct)))}:{msg}", flush=True)


def stream0_stride(vd) -> int:
    s = 0
    for c in vd.m_Channels:
        if c.dimension > 0 and c.stream == 0:
            end = c.offset + c.dimension * FMT_SIZE[c.format]
            if end > s:
                s = end
    return s


def get_stream2_off(vd) -> int:
    strides = {}
    for c in vd.m_Channels:
        if c.dimension > 0:
            end = c.offset + c.dimension * FMT_SIZE[c.format]
            if end > strides.get(c.stream, 0):
                strides[c.stream] = end
    align16 = lambda x: (x + 15) & ~15
    return align16(align16(vd.m_VertexCount * strides[0]) + vd.m_VertexCount * strides[1])


def is_pow2(n: int) -> bool:
    return n > 0 and (n & (n - 1)) == 0


def collect_ui_bundles(streaming_win: str) -> list[str]:
    rels = []
    if_dir = os.path.join(streaming_win, "Interface")
    if os.path.isdir(if_dir):
        for path in sorted(glob.glob(os.path.join(if_dir, "interface_*"))):
            base = os.path.basename(path)
            if base.endswith(".manifest") or "-decompressed" in base:
                continue
            if os.path.isfile(path):
                rels.append(os.path.relpath(path, streaming_win))
        for entry in sorted(os.listdir(if_dir)):
            sub = os.path.join(if_dir, entry)
            if not os.path.isdir(sub):
                continue
            for path in sorted(glob.glob(os.path.join(sub, "*"))):
                base = os.path.basename(path)
                if base.endswith(".manifest") or "-decompressed" in base:
                    continue
                if os.path.isfile(path):
                    rels.append(os.path.relpath(path, streaming_win))
    ev_dir = os.path.join(streaming_win, "Event")
    if os.path.isdir(ev_dir):
        for path in sorted(glob.glob(os.path.join(ev_dir, "event_bustup_texture4k_*_base_*"))):
            base = os.path.basename(path)
            if base.endswith(".manifest") or "positiondata" in base:
                continue
            if os.path.isfile(path):
                rels.append(os.path.relpath(path, streaming_win))
    return rels


# ---------------- UI MIPMAPS PATCH ----------------

_UI_STREAMING_WIN = ""
_UI_BACKUP_ROOT = ""


def _init_ui_worker(streaming_win: str, backup_root: str) -> None:
    global _UI_STREAMING_WIN, _UI_BACKUP_ROOT
    _UI_STREAMING_WIN = streaming_win
    _UI_BACKUP_ROOT = backup_root


def _patch_ui_one(rel: str):
    sys.modules.setdefault("UnityPy.UnityPyBoost", None)
    import UnityPy
    from PIL import Image
    from UnityPy.enums import TextureFormat
    from UnityPy.export import Texture2DConverter

    supported = {TextureFormat.BC7, TextureFormat.DXT5, TextureFormat.DXT1}
    target_path = os.path.join(_UI_STREAMING_WIN, rel)
    backup_path = os.path.join(_UI_BACKUP_ROOT, rel + ".og")

    if not os.path.isfile(backup_path):
        if not os.path.isfile(target_path):
            return 0, 0, 0
        os.makedirs(os.path.dirname(backup_path), exist_ok=True)
        shutil.copy2(target_path, backup_path)

    mip_bias = -0.25 if rel.startswith("Event/") or rel.startswith("Event\\") else -0.35
    env = UnityPy.load(backup_path)
    patched_info = {}

    for obj in env.objects:
        if obj.type.name != "Texture2D":
            continue
        d = obj.read()
        w, h = int(d.m_Width), int(d.m_Height)
        try:
            fmt = TextureFormat(d.m_TextureFormat)
        except ValueError:
            continue
        if d.m_MipCount != 1 or w < 64 or h < 64 or not is_pow2(w) or not is_pow2(h) or fmt not in supported:
            continue
        mip0_raw = bytes(d.get_image_data())
        if not mip0_raw:
            continue

        img = d.image.convert("RGBA")
        pm = img.convert("RGBa")
        mip_count = int(math.floor(math.log2(max(w, h)))) + 1
        chunks = [mip0_raw]
        platform = obj.assets_file.target_platform
        platform_blob = d.m_PlatformBlob

        for level in range(1, mip_count):
            mw = max(1, w >> level)
            mh = max(1, h >> level)
            pm = pm.resize((mw, mh), Image.Resampling.BOX)
            mip_rgba = pm.convert("RGBA")
            raw_k, _ = Texture2DConverter.image_to_texture2d(
                mip_rgba, fmt, platform, platform_blob, flip=True
            )
            chunks.append(raw_k)

        full_data = b"".join(chunks)
        d.m_MipCount = mip_count
        d.m_CompleteImageSize = len(full_data)
        d.image_data = full_data
        if d.m_StreamData is not None:
            d.m_StreamData.offset = 0
            d.m_StreamData.size = 0
            d.m_StreamData.path = ""
        d.m_IgnoreMasterTextureLimit = True
        d.m_TextureSettings.m_FilterMode = 2
        d.m_TextureSettings.m_Aniso = max(int(d.m_TextureSettings.m_Aniso), 4)
        d.m_TextureSettings.m_MipBias = mip_bias
        d.save()
        patched_info[obj.path_id] = (w, h, mip_count)

    if not patched_info:
        return 0, 0, 0

    tmp_path = target_path + ".tmp"
    with open(tmp_path, "wb") as f:
        f.write(env.file.save(packer="lz4"))
    os.replace(tmp_path, target_path)
    return 1, len(patched_info), 0


def run_ui_mipmaps(streaming_win: str, backup_root: str, dry_run: bool, pct_start: int, pct_end: int) -> None:
    rels = collect_ui_bundles(streaming_win)
    emit_progress(pct_start, f"Found {len(rels)} UI & portrait bundle(s) to scan...")
    if dry_run:
        print(f"[DRY-RUN] Would scan/patch {len(rels)} UI bundles into {streaming_win} (backups -> {backup_root})")
        return

    os.makedirs(backup_root, exist_ok=True)
    workers = max(1, min(6, (os.cpu_count() or 4)))
    total_b = 0
    total_t = 0
    with concurrent.futures.ProcessPoolExecutor(
        max_workers=workers, initializer=_init_ui_worker, initargs=(streaming_win, backup_root)
    ) as pool:
        for idx, (b, t, _) in enumerate(pool.map(_patch_ui_one, rels), 1):
            total_b += b
            total_t += t
            if idx % 20 == 0 or idx == len(rels):
                p = pct_start + int((pct_end - pct_start) * idx / max(1, len(rels)))
                emit_progress(p, f"UI mipmaps: {idx}/{len(rels)} scanned ({total_b} patched, {total_t} textures)...")
    print(f"[UI] Patched {total_b} bundle(s) / {total_t} texture(s).")


# ---------------- DUMPY RINGO SIDECAR PATCH ----------------

def quat_mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return [
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    ]


def u32_to_f32(u):
    return struct.unpack("<f", struct.pack("<I", u & 0xFFFFFFFF))[0]


def f32_to_u32(f):
    return struct.unpack("<I", struct.pack("<f", float(f)))[0]


def should_patch_clip(name: str, demo_only: bool = False) -> bool:
    low = name.lower()
    if any(s in low for s in EXCLUDED_ANIM_SUBSTRS):
        return False
    if demo_only:
        return name.startswith("pc001_fd_")
    if low.startswith("sd"):
        return False
    if name.startswith("pc001_fd_"):
        return True
    if name in STANDING_EXACT or name.startswith(STANDING_PREFIXES):
        return True
    return False


_DEMO_SRC_DIR = ""
_DEMO_DST_DIR = ""
_DEMO_TOS = None
_DEMO_DELTAS = None


def _init_demo_worker(src_dir: str, dst_dir: str, model_og: str, deltas_json: str) -> None:
    global _DEMO_SRC_DIR, _DEMO_DST_DIR, _DEMO_TOS, _DEMO_DELTAS
    sys.modules.setdefault("UnityPy.UnityPyBoost", None)
    import UnityPy
    _DEMO_SRC_DIR = src_dir
    _DEMO_DST_DIR = dst_dir
    env_m = UnityPy.load(model_og)
    av = next(o.read() for o in env_m.objects if o.type.name == "Avatar")
    _DEMO_TOS = {int(h): p for h, p in av.m_TOS}
    with open(deltas_json, "r") as f:
        _DEMO_DELTAS = json.load(f)["bones"]


def _patch_demo_one(name: str):
    import UnityPy
    src_path = os.path.join(_DEMO_SRC_DIR, name)
    dst_path = os.path.join(_DEMO_DST_DIR, name)
    env = UnityPy.load(src_path)
    clips = [
        o.read()
        for o in env.objects
        if o.type.name == "AnimationClip" and should_patch_clip(o.read().m_Name, demo_only=True)
    ]
    if not clips:
        return 0, 0
    for clip in clips:
        c = clip.m_MuscleClip.m_Clip.data
        sc = int(c.m_StreamedClip.curveCount)
        curve_cursor = 0
        curve_map = {}
        for b in clip.m_ClipBindingConstant.genericBindings:
            tid, attr = int(b.typeID), int(b.attribute)
            if tid == 4:
                if attr == 2:
                    cnt = 4
                    bp = _DEMO_TOS.get(int(b.path), "")
                    if bp in _DEMO_DELTAS and curve_cursor + 4 <= sc:
                        curve_map[bp] = curve_cursor
                elif attr in (1, 3, 4):
                    cnt = 3
                else:
                    cnt = 1
            else:
                cnt = 1
            curve_cursor += cnt
        if not curve_map:
            continue
        sd = list(c.m_StreamedClip.data)
        pos, n = 0, len(sd)
        while pos + 2 <= n:
            t = u32_to_f32(sd[pos])
            nk = sd[pos + 1]
            pos += 2
            if nk == 0 and math.isinf(t):
                break
            block_entries = {}
            for _ in range(nk):
                if pos + 5 > n:
                    break
                ci = sd[pos]
                block_entries[ci] = pos + 1
                pos += 5
            for bp, base in curve_map.items():
                if all((base + k) in block_entries for k in range(4)):
                    qd = _DEMO_DELTAS[bp]["qd_unity"]
                    offs = [block_entries[base + k] for k in range(4)]
                    for coeff_i in range(4):
                        q_c = [u32_to_f32(sd[offs[k] + coeff_i]) for k in range(4)]
                        q_new = quat_mul(q_c, qd)
                        for k in range(4):
                            sd[offs[k] + coeff_i] = f32_to_u32(q_new[k])
        c.m_StreamedClip.data = sd
        clip.save()

    tmp_path = dst_path + ".tmp"
    with open(tmp_path, "wb") as f:
        f.write(env.file.save(packer="lz4"))
    os.replace(tmp_path, dst_path)
    return 1, len(clips)


def run_dumpy_ringo(
    streaming_win: str, game_dir: str, data_dir: str, dry_run: bool, pct_start: int, pct_end: int
) -> None:
    import UnityPy

    meshes_gz = os.path.join(data_dir, "edited_meshes_compact.json.gz")
    deltas_json = os.path.join(data_dir, "idle_arm_deltas.json")
    char_src = os.path.join(streaming_win, "character")
    demo_src = os.path.join(streaming_win, "Demo")
    sidecar_root = os.path.join(game_dir, "BepInEx", "plugins", "SH2DeckPerf_DumpyRingo")
    char_dst = os.path.join(sidecar_root, "character")
    demo_dst = os.path.join(sidecar_root, "Demo")

    required = [
        meshes_gz,
        deltas_json,
        os.path.join(char_src, "pc001_dress00_model"),
        os.path.join(char_src, "pc001_dress01_model"),
        os.path.join(char_src, "pc001_field"),
        os.path.join(char_src, "pc001_event"),
    ]
    for r in required:
        if not os.path.isfile(r):
            raise FileNotFoundError(f"Required file not found: {r}")

    candidates = []
    for mpath in sorted(glob.glob(os.path.join(demo_src, "*.manifest"))):
        with open(mpath, "r", encoding="utf-8", errors="ignore") as mf:
            if "\n- Class: 74\n" in mf.read():
                name = os.path.basename(mpath)[:-len(".manifest")]
                if os.path.isfile(os.path.join(demo_src, name)):
                    candidates.append(name)

    if dry_run:
        print(f"[DRY-RUN] Would build Dumpy Ringo sidecar in {sidecar_root} (4 character + {len(candidates)} Demo candidates)")
        return

    os.makedirs(char_dst, exist_ok=True)
    os.makedirs(demo_dst, exist_ok=True)

    emit_progress(pct_start, "Loading compact Ringo mesh data...")
    with gzip.open(meshes_gz, "rt", encoding="utf-8") as f:
        edited = json.load(f)

    # 1. Patch pc001_dress00_model
    d00_src = os.path.join(char_src, "pc001_dress00_model")
    d00_dst = os.path.join(char_dst, "pc001_dress00_model")
    emit_progress(pct_start + 2, "Building pc001_dress00_model sidecar...")
    env00 = UnityPy.load(d00_src)
    d00_source_pts = {}
    d00_body_sw_buf = None
    d00_body_hashes = None
    d00_body_off2 = 0

    for obj in env00.objects:
        if obj.type.name != "Mesh":
            continue
        m = obj.read()
        name = m.m_Name
        if name not in edited:
            continue
        ed_verts = edited[name]["vertices"]
        vd = m.m_VertexData
        vcount = vd.m_VertexCount
        ch0 = vd.m_Channels[0]
        stride0 = stream0_stride(vd)
        buf = bytearray(vd.m_DataSize)

        if name in ("body_ms", "skin_ms", "skin_comp_L_ms", "skin_comp_R_ms"):
            accum = defaultdict(lambda: [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0])
            for i in range(vcount):
                ox, oy, oz = struct.unpack_from("<3f", buf, i * stride0 + ch0.offset)
                nx, ny, nz = ed_verts[i]
                key = (round(ox, 4), round(oy, 4), round(oz, 4))
                a = accum[key]
                a[0] += ox; a[1] += oy; a[2] += oz
                a[3] += nx - ox; a[4] += ny - oy; a[5] += nz - oz; a[6] += 1
            d00_source_pts[name] = [
                (a[0]/a[6], a[1]/a[6], a[2]/a[6], a[3]/a[6], a[4]/a[6], a[5]/a[6])
                for a in accum.values()
            ]

        min_x = min_y = min_z = float("inf")
        max_x = max_y = max_z = float("-inf")
        for i in range(vcount):
            base = i * stride0 + ch0.offset
            ox, oy, oz = struct.unpack_from("<3f", buf, base)
            nx, ny, nz = ed_verts[i]
            if (nx - ox) ** 2 + (ny - oy) ** 2 + (nz - oz) ** 2 > 1e-10:
                struct.pack_into("<3f", buf, base, nx, ny, nz)
                px, py, pz = nx, ny, nz
            else:
                px, py, pz = ox, oy, oz
            min_x = min(min_x, px); min_y = min(min_y, py); min_z = min(min_z, pz)
            max_x = max(max_x, px); max_y = max(max_y, py); max_z = max(max_z, pz)

        if name == "body_ms" and "skin_weights" in edited[name]:
            ed_sw = edited[name]["skin_weights"]
            off2 = get_stream2_off(vd)
            bone_votes = {}
            for i in range(vcount):
                w = struct.unpack_from("<4f", buf, off2 + i * 32)
                bi = struct.unpack_from("<4I", buf, off2 + i * 32 + 16)
                sw = ed_sw[i]
                if sw and abs(w[0] - sw[0][1]) < 0.02 and (len(sw) == 1 or abs(w[1] - sw[1][1]) < 0.02):
                    for k, (bn, bw) in enumerate(sw):
                        if k < 4 and bw > 0.1 and abs(w[k] - bw) < 0.02:
                            d = bone_votes.setdefault(bn, {})
                            d[bi[k]] = d.get(bi[k], 0) + 1
            name_to_idx = {bn: max(v.items(), key=lambda x: x[1])[0] for bn, v in bone_votes.items()}
            for i in range(vcount):
                sw = ed_sw[i]
                if not sw or any(bn not in name_to_idx for bn, _ in sw):
                    continue
                old_w = struct.unpack_from("<4f", buf, off2 + i * 32)
                old_bi = struct.unpack_from("<4I", buf, off2 + i * 32 + 16)
                old_map = {}
                for k in range(4):
                    if old_w[k] > 1e-5:
                        old_map[old_bi[k]] = old_map.get(old_bi[k], 0.0) + old_w[k]
                new_map = {}
                for bn, bw in sw:
                    idx_b = name_to_idx[bn]
                    new_map[idx_b] = new_map.get(idx_b, 0.0) + bw
                if max(abs(old_map.get(k, 0.0) - new_map.get(k, 0.0)) for k in set(old_map) | set(new_map)) > 1e-3:
                    top4 = sorted(new_map.items(), key=lambda x: -x[1])[:4]
                    tot = sum(bw for _, bw in top4)
                    ws, bis = [0.0]*4, [0]*4
                    for k, (idx_b, bw) in enumerate(top4):
                        ws[k] = bw / tot
                        bis[k] = idx_b
                    struct.pack_into("<4f", buf, off2 + i * 32, *ws)
                    struct.pack_into("<4I", buf, off2 + i * 32 + 16, *bis)
            d00_body_sw_buf = bytes(buf)
            d00_body_hashes = list(m.m_BoneNameHashes)
            d00_body_off2 = off2

        vd.m_DataSize = bytes(buf)
        aabb = m.m_LocalAABB
        aabb.m_Center.x = (min_x + max_x) * 0.5
        aabb.m_Center.y = (min_y + max_y) * 0.5
        aabb.m_Center.z = (min_z + max_z) * 0.5
        aabb.m_Extent.x = (max_x - min_x) * 0.5
        aabb.m_Extent.y = (max_y - min_y) * 0.5
        aabb.m_Extent.z = (max_z - min_z) * 0.5
        m.save()

    with open(d00_dst, "wb") as f:
        f.write(env00.file.save(packer="lz4"))

    # 2. Replicate to pc001_dress01_model
    emit_progress(pct_start + 5, "Building pc001_dress01_model sidecar...")
    env01 = UnityPy.load(os.path.join(char_src, "pc001_dress01_model"))
    TOL_SQ = 0.005 * 0.005
    FALLBACK = {0x0b57f2ed: 0xfb6d2e90, 0x3cb6157e: 0xb61b2880}
    for obj in env01.objects:
        if obj.type.name != "Mesh":
            continue
        m = obj.read()
        name = m.m_Name
        if name not in d00_source_pts:
            continue
        pts = d00_source_pts[name]
        vd = m.m_VertexData
        stride = stream0_stride(vd)
        pos_off = vd.m_Channels[0].offset
        buf = bytearray(vd.m_DataSize)
        min_x = min_y = min_z = float("inf")
        max_x = max_y = max_z = float("-inf")
        for i in range(vd.m_VertexCount):
            base = i * stride + pos_off
            ox, oy, oz = struct.unpack_from("<3f", buf, base)
            best_d2, best_delta = TOL_SQ, None
            for sx, sy, sz, dx, dy, dz in pts:
                d2 = (ox - sx) ** 2 + (oy - sy) ** 2 + (oz - sz) ** 2
                if d2 < best_d2:
                    best_d2 = d2
                    best_delta = (dx, dy, dz)
            if best_delta is not None and (best_delta[0]**2 + best_delta[1]**2 + best_delta[2]**2) > 1e-10:
                px, py, pz = ox + best_delta[0], oy + best_delta[1], oz + best_delta[2]
                struct.pack_into("<3f", buf, base, px, py, pz)
            else:
                px, py, pz = ox, oy, oz
            min_x = min(min_x, px); min_y = min(min_y, py); min_z = min(min_z, pz)
            max_x = max(max_x, px); max_y = max(max_y, py); max_z = max(max_z, pz)

        if name == "body_ms" and d00_body_sw_buf is not None:
            dst_off2 = get_stream2_off(vd)
            d01_h2i = {h: idx for idx, h in enumerate(m.m_BoneNameHashes)}
            idx_map = {}
            for i0, h in enumerate(d00_body_hashes):
                if h in d01_h2i:
                    idx_map[i0] = d01_h2i[h]
                elif h in FALLBACK and FALLBACK[h] in d01_h2i:
                    idx_map[i0] = d01_h2i[FALLBACK[h]]
            for i in range(vd.m_VertexCount):
                sw = struct.unpack_from("<4f", d00_body_sw_buf, d00_body_off2 + i * 32)
                sbi = struct.unpack_from("<4I", d00_body_sw_buf, d00_body_off2 + i * 32 + 16)
                new_map = {}
                for k in range(4):
                    if sw[k] > 1e-5 and sbi[k] in idx_map:
                        di = idx_map[sbi[k]]
                        new_map[di] = new_map.get(di, 0.0) + sw[k]
                if not new_map:
                    continue
                old_w = struct.unpack_from("<4f", buf, dst_off2 + i * 32)
                old_bi = struct.unpack_from("<4I", buf, dst_off2 + i * 32 + 16)
                old_map = {}
                for k in range(4):
                    if old_w[k] > 1e-5:
                        old_map[old_bi[k]] = old_map.get(old_bi[k], 0.0) + old_w[k]
                if max(abs(old_map.get(k, 0.0) - new_map.get(k, 0.0)) for k in set(old_map) | set(new_map)) > 1e-3:
                    top4 = sorted(new_map.items(), key=lambda x: -x[1])[:4]
                    tot = sum(bw for _, bw in top4)
                    ws, bis = [0.0]*4, [0]*4
                    for k, (di, bw) in enumerate(top4):
                        ws[k] = bw / tot
                        bis[k] = di
                    struct.pack_into("<4f", buf, dst_off2 + i * 32, *ws)
                    struct.pack_into("<4I", buf, dst_off2 + i * 32 + 16, *bis)

        vd.m_DataSize = bytes(buf)
        aabb = m.m_LocalAABB
        aabb.m_Center.x = (min_x + max_x) * 0.5
        aabb.m_Center.y = (min_y + max_y) * 0.5
        aabb.m_Center.z = (min_z + max_z) * 0.5
        aabb.m_Extent.x = (max_x - min_x) * 0.5
        aabb.m_Extent.y = (max_y - min_y) * 0.5
        aabb.m_Extent.z = (max_z - min_z) * 0.5
        m.save()

    with open(os.path.join(char_dst, "pc001_dress01_model"), "wb") as f:
        f.write(env01.file.save(packer="lz4"))

    # 3. Patch pc001_field and pc001_event idle arm-clearance
    emit_progress(pct_start + 8, "Building pc001_field & pc001_event animation sidecars...")
    av = next(o.read() for o in env00.objects if o.type.name == "Avatar")
    tos = {int(h): p for h, p in av.m_TOS}
    with open(deltas_json, "r") as f:
        deltas = json.load(f)["bones"]

    for nm in ("pc001_field", "pc001_event"):
        env_a = UnityPy.load(os.path.join(char_src, nm))
        for obj in env_a.objects:
            if obj.type.name != "AnimationClip":
                continue
            clip = obj.read()
            if not should_patch_clip(clip.m_Name, demo_only=False):
                continue
            c = clip.m_MuscleClip.m_Clip.data
            sc = int(c.m_StreamedClip.curveCount)
            curve_cursor = 0
            curve_map = {}
            for b in clip.m_ClipBindingConstant.genericBindings:
                tid, attr = int(b.typeID), int(b.attribute)
                if tid == 4:
                    if attr == 2:
                        cnt = 4
                        bp = tos.get(int(b.path), "")
                        if bp in deltas and curve_cursor + 4 <= sc:
                            curve_map[bp] = curve_cursor
                    elif attr in (1, 3, 4):
                        cnt = 3
                    else:
                        cnt = 1
                else:
                    cnt = 1
                curve_cursor += cnt
            sd = list(c.m_StreamedClip.data)
            pos, n = 0, len(sd)
            while pos + 2 <= n:
                t = u32_to_f32(sd[pos])
                nk = sd[pos + 1]
                pos += 2
                if nk == 0 and math.isinf(t):
                    break
                block_entries = {}
                for _ in range(nk):
                    if pos + 5 > n:
                        break
                    ci = sd[pos]
                    block_entries[ci] = pos + 1
                    pos += 5
                for bp, base in curve_map.items():
                    if all((base + k) in block_entries for k in range(4)):
                        qd = deltas[bp]["qd_unity"]
                        offs = [block_entries[base + k] for k in range(4)]
                        for coeff_i in range(4):
                            q_c = [u32_to_f32(sd[offs[k] + coeff_i]) for k in range(4)]
                            q_new = quat_mul(q_c, qd)
                            for k in range(4):
                                sd[offs[k] + coeff_i] = f32_to_u32(q_new[k])
            c.m_StreamedClip.data = sd
            clip.save()
        with open(os.path.join(char_dst, nm), "wb") as f:
            f.write(env_a.file.save(packer="lz4"))

    # 4. Patch Demo/* cutscene bundles into sidecar
    workers = max(1, min(6, (os.cpu_count() or 4)))
    patched_demo = 0
    with concurrent.futures.ProcessPoolExecutor(
        max_workers=workers,
        initializer=_init_demo_worker,
        initargs=(demo_src, demo_dst, d00_src, deltas_json),
    ) as pool:
        for idx, (ok, _) in enumerate(pool.map(_patch_demo_one, candidates), 1):
            patched_demo += ok
            if idx % 20 == 0 or idx == len(candidates):
                p = pct_start + 10 + int((pct_end - (pct_start + 10)) * idx / max(1, len(candidates)))
                emit_progress(p, f"Dumpy Ringo cutscenes: {idx}/{len(candidates)} scanned ({patched_demo} patched)...")
    print(f"[DumpyRingo] Built 4 character + {patched_demo} Demo sidecar bundle(s) at {sidecar_root}.")


# ---------------- UNINSTALL ----------------

def run_uninstall(game_dir: str, streaming_win: str, dry_run: bool) -> None:
    backup_root = os.path.join(game_dir, "SH2DeckPerf_backups", "ui")
    restored = 0
    if os.path.isdir(backup_root):
        for root, _, files in os.walk(backup_root):
            for fn in files:
                if not fn.endswith(".og"):
                    continue
                bpath = os.path.join(root, fn)
                rel = os.path.relpath(bpath, backup_root)[:-3]
                tpath = os.path.join(streaming_win, rel)
                if not dry_run:
                    os.makedirs(os.path.dirname(tpath), exist_ok=True)
                    shutil.copy2(bpath, tpath)
                restored += 1

    to_remove = [
        os.path.join(game_dir, "SH2DeckPerf_backups"),
        os.path.join(game_dir, "BepInEx", "plugins", "SH2DeckPerf.dll"),
        os.path.join(game_dir, "BepInEx", "plugins", "SH2DeckPerf_DumpyRingo"),
        os.path.join(game_dir, "BepInEx", "config", "com.deck.sh2perf.cfg"),
    ]
    if dry_run:
        print(f"[DRY-RUN] Would restore {restored} UI backups and remove SH2DeckPerf files.")
        return

    emit_progress(50, f"Restored {restored} vanilla UI bundle(s)...")
    for p in to_remove:
        if os.path.isdir(p):
            shutil.rmtree(p, ignore_errors=True)
        elif os.path.isfile(p):
            os.remove(p)
    emit_progress(100, f"Uninstall complete! Restored {restored} UI bundle(s).")


# ---------------- STEAM LAUNCH OPTIONS (localconfig.vdf) ----------------

def _find_localconfig_vdfs() -> list[str]:
    home = os.path.expanduser("~")
    pats = [
        os.path.join(home, ".local/share/Steam/userdata/*/config/localconfig.vdf"),
        os.path.join(home, ".steam/steam/userdata/*/config/localconfig.vdf"),
    ]
    seen = set()
    out = []
    for pat in pats:
        for p in sorted(glob.glob(pat)):
            rp = os.path.realpath(p)
            if rp not in seen and os.path.isfile(rp):
                seen.add(rp)
                out.append(rp)
    return out


def _shutdown_steam_if_running(skip: bool = False) -> bool:
    if skip:
        return False
    try:
        r = subprocess.run(["pgrep", "-x", "steam"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        if r.returncode != 0:
            return False
        emit_progress(92, "Closing Steam briefly to save Launch Options...")
        subprocess.run(["steam", "-shutdown"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        for _ in range(20):
            time.sleep(0.5)
            chk = subprocess.run(["pgrep", "-x", "steam"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            if chk.returncode != 0:
                return True
        return False
    except Exception:
        return False


def _find_app_block_span(text: str, app_id: str):
    pat = re.compile(rf'(?m)^(\t+)"{re.escape(app_id)}"\s*\r?\n\1\{{')
    for m in pat.finditer(text):
        indent = m.group(1)
        open_idx = text.find("{", m.end() - 1)
        if open_idx == -1:
            continue
        depth = 0
        pos = open_idx
        while pos < len(text):
            ch = text[pos]
            if ch == "{":
                depth += 1
            elif ch == "}":
                depth -= 1
                if depth == 0:
                    return open_idx, pos, indent
            pos += 1
    return None


def patch_steam_launch_options(remove: bool = False, dry_run: bool = False, skip_shutdown: bool = False) -> str:
    vdfs = _find_localconfig_vdfs()
    if not vdfs:
        msg = "[LaunchOptions] No Steam localconfig.vdf found — add manually in Steam."
        print(msg, flush=True)
        return msg

    if not dry_run:
        _shutdown_steam_if_running(skip=skip_shutdown)

    updated = 0
    already = 0
    for vdf in vdfs:
        txt = open(vdf, "r", encoding="utf-8", errors="ignore").read()
        span = _find_app_block_span(txt, APP_ID)
        if not span:
            continue
        open_idx, close_idx, indent = span
        block = txt[open_idx:close_idx + 1]
        lo_pat = re.compile(r'(?m)^(\t+)"LaunchOptions"\t\t"(.*)"\r?$')
        m = lo_pat.search(block)

        if remove:
            if not m or "winhttp=n,b" not in m.group(2):
                continue
            cleaned = re.sub(r'WINEDLLOVERRIDES=\\"winhttp=n,b\\"\s*', "", m.group(2))
            cleaned = cleaned.replace("WINEDLLOVERRIDES=\"winhttp=n,b\"", "").strip()
            if cleaned in ("", "%command%"):
                new_block = block[:m.start()] + block[m.end():]
                new_block = re.sub(r"\n\n+", "\n", new_block)
            else:
                new_line = f'{m.group(1)}"LaunchOptions"\t\t"{cleaned}"'
                new_block = block[:m.start()] + new_line + block[m.end():]
            if dry_run:
                print(f"[DRY-RUN] Would remove LaunchOptions override in {vdf}", flush=True)
                updated += 1
                continue
        else:
            if m and "winhttp=n,b" in m.group(2):
                already += 1
                continue
            if m:
                existing = m.group(2)
                if "%command%" in existing:
                    new_val = f'WINEDLLOVERRIDES=\\"winhttp=n,b\\" {existing}'
                else:
                    new_val = f'WINEDLLOVERRIDES=\\"winhttp=n,b\\" %command% {existing}'
                new_line = f'{m.group(1)}"LaunchOptions"\t\t"{new_val}"'
                new_block = block[:m.start()] + new_line + block[m.end():]
            else:
                insert_line = f'{indent}\t"LaunchOptions"\t\t"{LAUNCH_OPT_VDF_ESCAPED}"\n{indent}}}'
                new_block = block[:len(block) - 1].rstrip(" \t") + insert_line
            if dry_run:
                print(f"[DRY-RUN] Would set LaunchOptions in {vdf}", flush=True)
                updated += 1
                continue

        bak = vdf + ".sh2deckperf.bak"
        if not os.path.isfile(bak):
            shutil.copy2(vdf, bak)
        new_txt = txt[:open_idx] + new_block + txt[close_idx + 1:]
        tmp = vdf + ".tmp"
        with open(tmp, "w", encoding="utf-8") as f:
            f.write(new_txt)
        os.replace(tmp, vdf)
        updated += 1

    if remove:
        msg = f"[LaunchOptions] Cleaned {updated} Steam profile(s)."
    elif updated > 0:
        msg = f"✓ [LaunchOptions] Automatically configured for Soul Hackers 2 ({updated} profile(s))."
    elif already > 0:
        msg = f"✓ [LaunchOptions] Already configured in Steam ({already} profile(s))."
    else:
        msg = "[LaunchOptions] AppID 1777620 not found in localconfig.vdf — add manually in Steam."
    print(msg, flush=True)
    return msg


def main(argv: list[str] | None = None) -> int:
    if sys.stdout is None:
        sys.stdout = open(os.devnull, "w", encoding="utf-8")
    if sys.stderr is None:
        sys.stderr = open(os.devnull, "w", encoding="utf-8")

    ap = argparse.ArgumentParser()
    ap.add_argument("--game-dir", required=True)
    ap.add_argument("--data-dir", required=False, default="")
    ap.add_argument("--ui-mipmaps", action="store_true")
    ap.add_argument("--dumpy-ringo", action="store_true")
    ap.add_argument("--set-launch-options", action="store_true")
    ap.add_argument("--remove-launch-options", action="store_true")
    ap.add_argument("--skip-steam-shutdown", action="store_true")
    ap.add_argument("--uninstall", action="store_true")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)

    game_dir = os.path.abspath(args.game_dir)
    streaming_win = os.path.join(game_dir, "SOUL HACKERS2_Data", "StreamingAssets", "win")
    if not os.path.isdir(streaming_win):
        print(f"ERROR: Could not find {streaming_win}", file=sys.stderr)
        return 1

    t0 = time.time()
    if args.uninstall:
        run_uninstall(game_dir, streaming_win, args.dry_run)
        if args.remove_launch_options:
            patch_steam_launch_options(remove=True, dry_run=args.dry_run, skip_shutdown=args.skip_steam_shutdown)
        return 0

    if args.ui_mipmaps:
        pct_end = 50 if args.dumpy_ringo else 90
        run_ui_mipmaps(streaming_win, os.path.join(game_dir, "SH2DeckPerf_backups", "ui"), args.dry_run, 5, pct_end)

    if args.dumpy_ringo:
        if not args.data_dir or not os.path.isdir(args.data_dir):
            print("ERROR: --data-dir is required for --dumpy-ringo", file=sys.stderr)
            return 1
        pct_start = 52 if args.ui_mipmaps else 5
        run_dumpy_ringo(streaming_win, game_dir, os.path.abspath(args.data_dir), args.dry_run, pct_start, 90)

    if args.set_launch_options:
        patch_steam_launch_options(remove=False, dry_run=args.dry_run, skip_shutdown=args.skip_steam_shutdown)

    emit_progress(100, f"All patching complete in {time.time() - t0:.1f}s!")
    return 0


if __name__ == "__main__":
    sys.exit(main())
