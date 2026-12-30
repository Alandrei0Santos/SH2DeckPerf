[English](../TECHNICAL.md) | [日本語](TECHNICAL.ja.md) | [Español](TECHNICAL.es.md) | [Français](TECHNICAL.fr.md) | **Italiano** | [Deutsch](TECHNICAL.de.md) | [한국어](TECHNICAL.ko.md) | [简体中文](TECHNICAL.zh-CN.md) | [繁體中文](TECHNICAL.zh-TW.md)

# SH2DeckPerf — Documentazione tecnica (`v1.0.0`)

## 1. Plugin runtime (`SH2DeckPerf.dll`)
- **Framework:** BepInEx 6 Unity IL2CPP (`6.0.0-be.652`, commit `8621f84`) su Unity `2020.3.24f1`.
- **Target:** `SOUL HACKERS2.exe` / `GameAssembly.dll` (hook HarmonyX sui metodi non offuscati).

### Preset grafico Steam Deck (`SteamDeckQualityValue = 6`)
- Disattiva `AtSSAORenderer`, `AtMotionBlurRenderer`, aberrazione cromatica e vignettatura.
- Ombre a `1024px` / `2` cascate / `35m`; ombre puntiformi disattivate.
- Limite di `4` luci dinamiche per oggetto (originale: `8`), anisotropico `16x`, `LOD Bias 1.0`.
- Soppressione log, throttling di `UnloadUnusedAssets` (`180s`), fix del blending di movimento (`6.0 / Hz`) e protezione `ExclusiveFullScreen` su Wine 11.0 / Gamescope.

### Opzione `Ringo Formosa` e redirect sidecar
- Aggiunge `(ePcConfigType)100` in *Sistema → Configurazione → Gioco* in tutte le 9 lingue.
- Reindirizza `AssetBundle.LoadFromFile*` verso `BepInEx/plugins/SH2DeckPerf_DumpyRingo/` lasciando intatti i file originali.
- Ricaricamento live con `UnloadAssetBundle(false)` / `AssetBundle.Unload(false)` per non distruggere i materiali in battaglia.

## 2. Patcher locale AssetBundle (`patch_all.py`)
- Nessun file di gioco ridistribuito; esecuzione locale tramite `UnityPy` + `Pillow`.
- **Mipmap 2D (`--ui-mipmaps`):** backup in `SH2DeckPerf_backups/ui/` e generazione di mipmap BOX premoltiplicate (Trilinear, aniso `4x`) per texture `BC7`/`DXT5`/`DXT1` (`mipCount == 1`).
- **Sidecar `Dumpy Ringo` (`--dumpy-ringo`):** applica `edited_meshes_compact.json.gz` (48,5 KB), pesi ossei **Stream 2** di `body_ms`, replica su `pc001_dress01_model` e `idle_arm_deltas.json` (1,9 KB).

## 3. Integrazione Steam (`localconfig.vdf`)
- Su Linux arresta Steam (`steam -shutdown`), crea `.sh2deckperf.bak` e aggiunge `WINEDLLOVERRIDES="winhttp=n,b" %command%` per AppID `1777620`. Non necessario su Windows.

## 4. Build (Python 3 + GTK 3 AppImage / Tkinter EXE)
- Python 3 + GTK 3 nativo in AppImage (Linux/SteamOS, ~1.2 MB) e Tkinter/PyInstaller (Windows).
- `git tag v1.0.0 && git push --tags` genera automaticamente i binari Windows `.exe` e Linux tramite GitHub Actions.
