[English](../TECHNICAL.md) | [日本語](TECHNICAL.ja.md) | [Español](TECHNICAL.es.md) | [Français](TECHNICAL.fr.md) | [Italiano](TECHNICAL.it.md) | [Deutsch](TECHNICAL.de.md) | [한국어](TECHNICAL.ko.md) | **简体中文** | [繁體中文](TECHNICAL.zh-TW.md)

# SH2DeckPerf — 技术文档 (`v1.0.0`)

## 1. 运行时插件 (`SH2DeckPerf.dll`)
- **框架：** BepInEx 6 Unity IL2CPP (`6.0.0-be.652`, commit `8621f84`)，目标 Unity `2020.3.24f1`。
- **目标：** `SOUL HACKERS2.exe` / `GameAssembly.dll`（对未混淆方法应用 HarmonyX Hook）。

### Steam Deck 图形预设 (`SteamDeckQualityValue = 6`)
- 禁用 `AtSSAORenderer`、`AtMotionBlurRenderer`、色差与暗角。
- 阴影调整为 `1024px` / `2` 级联 / `35m`，禁用点光源阴影。
- 单物体动态光源上限 `4`（原版 `8`），`16x` 各向异性过滤，`LOD Bias 1.0`。
- 抑制冗余日志、限制 `UnloadUnusedAssets`（`180s`）、动态移动混合时间修正（`6.0 / Hz`），并阻止 Wine 11.0 / Gamescope 下的异常 `ExclusiveFullScreen` 切换。

### 多语言 `肉感林檎` 开关与 Sidecar 重定向
- 在 *系统 → 设置 → 游戏性* 添加 `(ePcConfigType)100`（支持全部 9 种语言）。
- Hook `AssetBundle.LoadFromFile*` 将林檎相关包重定向至 `BepInEx/plugins/SH2DeckPerf_DumpyRingo/`，原版文件保持 100% 不变。
- 实时重载使用 `UnloadAssetBundle(false)` / `AssetBundle.Unload(false)`，避免销毁战斗/缓存池中的材质与网格。

## 2. 本地 AssetBundle 修补器 (`patch_all.py`)
- 不分发任何受版权保护的游戏资产；本地通过 `UnityPy` + `Pillow` 生成。
- **2D UI Mipmaps (`--ui-mipmaps`)：** 自动备份至 `SH2DeckPerf_backups/ui/`，为 `BC7`/`DXT5`/`DXT1`（`mipCount == 1`）生成预乘 Alpha BOX Mipmap，并启用 Trilinear + `4x` 各向异性过滤。
- **`Dumpy Ringo` Sidecar (`--dumpy-ringo`)：** 应用 `edited_meshes_compact.json.gz`（48.5 KB）、修补 `body_ms` 的 **Stream 2** 骨骼权重、同步至 `pc001_dress01_model` 并应用 `idle_arm_deltas.json`（1.9 KB）。

## 3. Steam 集成 (`localconfig.vdf`)
- Linux 下自动执行 `steam -shutdown`、备份 `.sh2deckperf.bak`，并为 AppID `1777620` 写入 `WINEDLLOVERRIDES="winhttp=n,b" %command%`。Windows 下原生加载，无需启动项。

## 4. 构建 (Python 3 + GTK 3 AppImage / Tkinter EXE)
- Linux/SteamOS：Python 3 + 原生 GTK 3 AppImage（约 1.2 MB）。Windows：Tkinter/PyInstaller EXE。
- 执行 `git tag v1.0.0 && git push --tags` 即可通过 GitHub Actions 自动构建 Windows `.exe` 和 Linux 二进制文件。
