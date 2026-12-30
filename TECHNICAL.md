**English** | [日本語](docs/TECHNICAL.ja.md) | [Español](docs/TECHNICAL.es.md) | [Français](docs/TECHNICAL.fr.md) | [Italiano](docs/TECHNICAL.it.md) | [Deutsch](docs/TECHNICAL.de.md) | [한국어](docs/TECHNICAL.ko.md) | [简体中文](docs/TECHNICAL.zh-CN.md) | [繁體中文](docs/TECHNICAL.zh-TW.md)

# SH2DeckPerf — Technical Documentation (`v1.0.0`)

This document covers the architecture, runtime patches, local AssetBundle patcher, Steam integration, and build pipeline for **SH2DeckPerf**.

---

## 1. Runtime Plugin (`SH2DeckPerf.dll`)

- **Framework:** BepInEx 6 Unity IL2CPP (`6.0.0-be.652`, commit `8621f84`) targeting Unity `2020.3.24f1`.
- **Target:** `SOUL HACKERS2.exe` / `GameAssembly.dll` (HarmonyX hooks on non-obfuscated methods).

### Steam Deck Graphics Preset (`SteamDeckQualityValue = 6`)
- Added as a selectable preset under **System → Config → Graphic**.
- Under-the-hood overrides when active:
  - Disables heavy post-processing (`AtSSAORenderer`, `AtMotionBlurRenderer`, Chromatic Aberration, Vignette).
  - Shadow quality tuned to `1024px` / `2` cascades / `35m` distance; point shadows disabled.
  - Dynamic lights capped to `4` per object (vanilla: `8`).
  - `16x` Anisotropic filtering, `LOD Bias 1.0`.
  - Particle cap tuning, Unity/CRIWARE warning & log suppression in `Player.log`, and `UnloadUnusedAssets` throttling (`180s` cooldown) to reduce frame spikes.
- **Movement Blend Fix:** Adjusts `m_PlayerMoveMotionBlendTime` dynamically based on display refresh rate (`6.0 / Hz`).
- **SteamOS / Gamescope Display Guard:** Hooks `ConfigCtrl.setScreenMode` and `Screen.SetResolution` (3- and 4-arg overloads) to block rogue `ExclusiveFullScreen` transitions under Wine 11.0 / Gamescope.

### Localized `Dumpy Ringo` Config Toggle & Sidecar Redirect
- Adds `(ePcConfigType)100` under **System → Config → Gameplay** across all 9 `Game.Common.eLocation` languages:
  - `Jp`: デッカリンゴ | `En`: Dumpy Ringo | `Es`: Ringo Caderona | `Fr`: Ringo Pulpeuse | `It`: Ringo Formosa | `Gr`: Pralle Ringo | `Ko`: 빵빵 링고 | `Cn`: 肉感林檎 | `Tw`: 肉感林檎
- Hooks `AssetBundle.LoadFromFile(string)`, `LoadFromFileAsync(string)`, `LoadFromFile_Internal`, and `LoadFromFileAsync_Internal` to redirect Ringo's 4 character bundles and matching `Demo/*` cutscene bundles from `BepInEx/plugins/SH2DeckPerf_DumpyRingo/` when enabled.
- Vanilla files under `SOUL HACKERS2_Data/StreamingAssets/win/` remain 100% untouched.
- **Live Reload:** Calling `Terminate()` → `EvictCachedRingoResources()` → `Initialize(...)` swaps Ringo in-room. Uses `UnloadAssetBundle(false)` and `AssetBundle.Unload(false)` so pooled/battle materials and meshes are never destroyed, re-mounts weapons in dungeons, and re-snaps the saved idle Animator state hash on Camp unpause.

---

## 2. Local AssetBundle Patcher (`patch_all.py`)

Zero copyrighted Atlus assets are redistributed. All bundle edits run locally via `UnityPy` + `Pillow` (using `uv` when available, or a cached venv under `UserCacheDir/sh2deckperf/venv`).

### 2D UI Mipmaps (`--ui-mipmaps`)
- Scans `StreamingAssets/win/Interface/` (all language folders included) and `Event/event_bustup_texture4k_*_base_*`.
- Backups are written once to `<game_dir>/SH2DeckPerf_backups/ui/**/*.og`.
- For `mipCount == 1`, power-of-two (`>= 64px`) `BC7` / `DXT5` / `DXT1` textures:
  - Generates a full premultiplied-alpha `BOX`-filtered mipmap chain.
  - Sets `m_IgnoreMasterTextureLimit = true`, Trilinear filtering (`m_FilterMode = 2`), `m_Aniso >= 4`, and `m_MipBias` (`-0.25` for portraits, `-0.35` for UI).
  - Re-packs with LZ4 and replaces atomically via `.tmp` + `os.replace`.

### Dumpy Ringo Sidecar Build (`--dumpy-ringo`)
- Reads untouched vanilla `pc001_dress00_model`, `pc001_dress01_model`, `pc001_field`, `pc001_event`, and `Demo/*.manifest` (`Class: 74` AnimationClips).
- Applies compact vertex edits (`edited_meshes_compact.json.gz`, `48.5 KB`) across `body_ms`, `skin_ms`, `comp_R_ms`, `comp_L_ms`, `skin_comp_R_ms`, and `skin_comp_L_ms` while preserving original smooth Unity normals (Channel 1) for anime outlines.
- Patches **Unity Stream 2** bone weights (`ch[12]` weights + `ch[13]` indices, 16-byte aligned) on `body_ms` to prevent front-shorts clipping during walk/run without distorting the rest pose.
- Replicates mesh deltas and Stream 2 weights to `pc001_dress01_model` using spatial nearest-neighbor matching (`5 mm`) and `m_BoneNameHashes`.
- Applies standing/idle/cutscene arm-clearance quaternion deltas (`idle_arm_deltas.json`, `1.9 KB`) to `pc001_field`, `pc001_event`, and matching `Demo/*` clips.

---

## 3. Steam Integration (`localconfig.vdf`)

- Automatically detects *Soul Hackers 2* (AppID `1777620`) across standard Steam paths, `/run/media/*`, and `libraryfolders.vdf` on both Linux and Windows.
- On **Linux / SteamOS**, gracefully shuts down Steam (`steam -shutdown`), creates `<vdf>.sh2deckperf.bak`, and inserts/updates `WINEDLLOVERRIDES="winhttp=n,b" %command%` in the `1777620` block.
- On **Windows**, `winhttp.dll` loads natively with no launch option required.
- On **Uninstall**, strips the override on Linux while preserving any other launch options, restores all `.og` UI backups, and removes `SH2DeckPerf.dll`, `SH2DeckPerf_DumpyRingo/`, `SH2DeckPerf_backups/`, and `com.deck.sh2perf.cfg`.

---

## 4. Build & Release (Python 3 + GTK 3 AppImage / Tkinter EXE)

- **Stack:** Python 3 + native GTK 3 (`PyGObject`) AppImage on Linux/SteamOS (~1.2 MB, zero bundled runtime) + Tkinter/PyInstaller EXE on Windows.
- **GitHub Actions CI (`.github/workflows/release.yml`):**
  Push a `v*` tag to build and publish both `SH2DeckPerf-Installer-Windows-x64.exe` and `SH2DeckPerf-Installer-Linux-x64.AppImage`:
  ```bash
  git tag v1.0.0
  git push --tags
  ```
- **Local build:**
  ```bash
  bash installer/packaging/build_appimage.sh
  ```
