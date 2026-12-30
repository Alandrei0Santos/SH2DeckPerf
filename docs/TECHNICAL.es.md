[English](../TECHNICAL.md) | [日本語](TECHNICAL.ja.md) | **Español** | [Français](TECHNICAL.fr.md) | [Italiano](TECHNICAL.it.md) | [Deutsch](TECHNICAL.de.md) | [한국어](TECHNICAL.ko.md) | [简体中文](TECHNICAL.zh-CN.md) | [繁體中文](TECHNICAL.zh-TW.md)

# SH2DeckPerf — Documentación técnica (`v1.0.0`)

## 1. Plugin en tiempo de ejecución (`SH2DeckPerf.dll`)
- **Framework:** BepInEx 6 Unity IL2CPP (`6.0.0-be.652`, commit `8621f84`) para Unity `2020.3.24f1`.
- **Objetivo:** `SOUL HACKERS2.exe` / `GameAssembly.dll` (hooks HarmonyX en métodos no ofuscados).

### Preajuste gráfico de Steam Deck (`SteamDeckQualityValue = 6`)
- Desactiva `AtSSAORenderer`, `AtMotionBlurRenderer`, aberración cromática y viñeteado.
- Sombras a `1024px` / `2` cascadas / `35m`; sombras de luz puntual desactivadas.
- Máximo `4` luces dinámicas por objeto (original: `8`), filtrado anisotrópico `16x`, `LOD Bias 1.0`.
- Supresión de logs, limitación de `UnloadUnusedAssets` (`180s`), ajuste dinámico de mezcla de movimiento (`6.0 / Hz`) y protección contra `ExclusiveFullScreen` en Wine 11.0 / Gamescope.

### Selector `Ringo Caderona` y redirección sidecar
- Añade `(ePcConfigType)100` en *Sistema → Configuración → Jugabilidad* en los 9 idiomas del juego.
- Intercepta `AssetBundle.LoadFromFile*` para redirigir los bundles de Ringo desde `BepInEx/plugins/SH2DeckPerf_DumpyRingo/` manteniendo los archivos originales intactos.
- La recarga en vivo usa `UnloadAssetBundle(false)` / `AssetBundle.Unload(false)` para evitar destruir materiales o mallas en combate.

## 2. Parcheador local de AssetBundles (`patch_all.py`)
- Cero activos con derechos de autor redistribuidos; se ejecuta localmente con `UnityPy` + `Pillow`.
- **Mipmaps 2D (`--ui-mipmaps`):** respalda en `SH2DeckPerf_backups/ui/` y genera mipmaps BOX con alfa premultiplicado, Trilinear y `4x` aniso para texturas `BC7`/`DXT5`/`DXT1` (`mipCount == 1`).
- **Sidecar `Dumpy Ringo` (`--dumpy-ringo`):** aplica `edited_meshes_compact.json.gz` (48.5 KB), pesos óseos en **Stream 2** de `body_ms`, replicación a `pc001_dress01_model` y deltas `idle_arm_deltas.json` (1.9 KB).

## 3. Integración con Steam (`localconfig.vdf`)
- En Linux cierra Steam (`steam -shutdown`), respalda `.sh2deckperf.bak` y configura `WINEDLLOVERRIDES="winhttp=n,b" %command%` para el AppID `1777620`. En Windows no es necesario.

## 4. Compilación (Python 3 + GTK 3 AppImage / Tkinter EXE)
- Python 3 + GTK 3 nativo en AppImage (Linux/SteamOS, ~1.2 MB) y Tkinter/PyInstaller (Windows).
- `git tag v1.0.0 && git push --tags` genera automáticamente el `.exe` de Windows y el binario de Linux en GitHub Actions.
