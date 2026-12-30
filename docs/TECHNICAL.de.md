[English](../TECHNICAL.md) | [日本語](TECHNICAL.ja.md) | [Español](TECHNICAL.es.md) | [Français](TECHNICAL.fr.md) | [Italiano](TECHNICAL.it.md) | **Deutsch** | [한국어](TECHNICAL.ko.md) | [简体中文](TECHNICAL.zh-CN.md) | [繁體中文](TECHNICAL.zh-TW.md)

# SH2DeckPerf — Technische Dokumentation (`v1.0.0`)

## 1. Laufzeit-Plugin (`SH2DeckPerf.dll`)
- **Framework:** BepInEx 6 Unity IL2CPP (`6.0.0-be.652`, commit `8621f84`) für Unity `2020.3.24f1`.
- **Ziel:** `SOUL HACKERS2.exe` / `GameAssembly.dll` (HarmonyX-Hooks auf nicht verschleierte Methoden).

### Steam-Deck-Grafikprofil (`SteamDeckQualityValue = 6`)
- Deaktiviert `AtSSAORenderer`, `AtMotionBlurRenderer`, chromatische Aberration und Vignette.
- Schatten auf `1024px` / `2` Kaskaden / `35m`; Punktschatten deaktiviert.
- Dynamische Lichter begrenzt auf `4` pro Objekt (Original: `8`), `16x` anisotrope Filterung, `LOD Bias 1.0`.
- Log-Unterdrückung, `UnloadUnusedAssets`-Drosselung (`180s`), Bewegungsblend-Korrektur (`6.0 / Hz`) und `ExclusiveFullScreen`-Schutz unter Wine 11.0 / Gamescope.

### Option `Pralle Ringo` & Sidecar-Umleitung
- Fügt `(ePcConfigType)100` unter *System → Optionen → Gameplay* in allen 9 Spielsprachen hinzu.
- Leitet `AssetBundle.LoadFromFile*` auf `BepInEx/plugins/SH2DeckPerf_DumpyRingo/` um; Originaldateien bleiben unverändert.
- Live-Reload nutzt `UnloadAssetBundle(false)` / `AssetBundle.Unload(false)`, sodass Kampf-Materialien nicht zerstört werden.

## 2. Lokaler AssetBundle-Patcher (`patch_all.py`)
- Keine urheberrechtlich geschützten Assets enthalten; läuft lokal mit `UnityPy` + `Pillow`.
- **2D-UI-Mipmaps (`--ui-mipmaps`):** Backup in `SH2DeckPerf_backups/ui/`, prämultiplizierte BOX-Mipmaps (Trilinear, `4x` Aniso) für `BC7`/`DXT5`/`DXT1` (`mipCount == 1`).
- **Sidecar `Dumpy Ringo` (`--dumpy-ringo`):** wendet `edited_meshes_compact.json.gz` (48,5 KB), **Stream 2**-Knochengewichte auf `body_ms`, Replikation auf `pc001_dress01_model` und `idle_arm_deltas.json` (1,9 KB) an.

## 3. Steam-Integration (`localconfig.vdf`)
- Unter Linux: `steam -shutdown`, Backup `.sh2deckperf.bak`, setzt `WINEDLLOVERRIDES="winhttp=n,b" %command%` für AppID `1777620`. Unter Windows nicht nötig.

## 4. Build (Python 3 + GTK 3 AppImage / Tkinter EXE)
- Python 3 + natives GTK 3 als AppImage (Linux/SteamOS, ~1.2 MB) und Tkinter/PyInstaller (Windows).
- `git tag v1.0.0 && git push --tags` erstellt Windows-`.exe` und Linux-Binary automatisch via GitHub Actions.
