[English](../TECHNICAL.md) | [日本語](TECHNICAL.ja.md) | [Español](TECHNICAL.es.md) | **Français** | [Italiano](TECHNICAL.it.md) | [Deutsch](TECHNICAL.de.md) | [한국어](TECHNICAL.ko.md) | [简体中文](TECHNICAL.zh-CN.md) | [繁體中文](TECHNICAL.zh-TW.md)

# SH2DeckPerf — Documentation technique (`v1.0.0`)

## 1. Plugin d’exécution (`SH2DeckPerf.dll`)
- **Framework :** BepInEx 6 Unity IL2CPP (`6.0.0-be.652`, commit `8621f84`) pour Unity `2020.3.24f1`.
- **Cible :** `SOUL HACKERS2.exe` / `GameAssembly.dll` (hooks HarmonyX sur les méthodes non obfusquées).

### Préréglage graphique Steam Deck (`SteamDeckQualityValue = 6`)
- Désactive `AtSSAORenderer`, `AtMotionBlurRenderer`, aberration chromatique et vignettage.
- Ombres `1024px` / `2` cascades / `35m` ; ombres ponctuelles désactivées.
- Limite à `4` lumières dynamiques par objet (original : `8`), anisotropie `16x`, `LOD Bias 1.0`.
- Suppression des journaux verbeux, limitation de `UnloadUnusedAssets` (`180s`), correction du blending de mouvement (`6.0 / Hz`) et garde-fou `ExclusiveFullScreen` sous Wine 11.0 / Gamescope.

### Option `Ringo Pulpeuse` et redirection sidecar
- Ajoute `(ePcConfigType)100` dans *Système → Configuration → Jouabilité* pour les 9 langues.
- Intercepte `AssetBundle.LoadFromFile*` vers `BepInEx/plugins/SH2DeckPerf_DumpyRingo/` sans modifier les fichiers d’origine.
- Le rechargement à chaud utilise `UnloadAssetBundle(false)` / `AssetBundle.Unload(false)` pour préserver les matériaux en combat.

## 2. Patcheur local d’AssetBundles (`patch_all.py`)
- Aucun fichier du jeu redistribué ; exécution locale via `UnityPy` + `Pillow`.
- **Mipmaps 2D (`--ui-mipmaps`) :** sauvegarde dans `SH2DeckPerf_backups/ui/` et génération de mipmaps BOX pré-multipliés (Trilinear, aniso `4x`) sur les textures `BC7`/`DXT5`/`DXT1` (`mipCount == 1`).
- **Sidecar `Dumpy Ringo` (`--dumpy-ringo`) :** applique `edited_meshes_compact.json.gz` (48,5 Ko), les poids d’os **Stream 2** de `body_ms`, la réplication vers `pc001_dress01_model` et `idle_arm_deltas.json` (1,9 Ko).

## 3. Intégration Steam (`localconfig.vdf`)
- Sous Linux : arrêt propre (`steam -shutdown`), sauvegarde `.sh2deckperf.bak`, ajout de `WINEDLLOVERRIDES="winhttp=n,b" %command%` pour l’AppID `1777620`. Non requis sous Windows.

## 4. Compilation (Python 3 + GTK 3 AppImage / Tkinter EXE)
- Python 3 + GTK 3 natif en AppImage (Linux/SteamOS, ~1.2 MB) et Tkinter/PyInstaller (Windows).
- `git tag v1.0.0 && git push --tags` compile automatiquement les binaires Windows `.exe` et Linux via GitHub Actions.
