[English](../TECHNICAL.md) | [日本語](TECHNICAL.ja.md) | [Español](TECHNICAL.es.md) | [Français](TECHNICAL.fr.md) | [Italiano](TECHNICAL.it.md) | [Deutsch](TECHNICAL.de.md) | [한국어](TECHNICAL.ko.md) | [简体中文](TECHNICAL.zh-CN.md) | **繁體中文**

# SH2DeckPerf — 技術文件 (`v1.0.0`)

## 1. 執行期外掛 (`SH2DeckPerf.dll`)
- **框架：** BepInEx 6 Unity IL2CPP (`6.0.0-be.652`, commit `8621f84`)，目標 Unity `2020.3.24f1`。
- **目標：** `SOUL HACKERS2.exe` / `GameAssembly.dll`（對未混淆方法套用 HarmonyX Hook）。

### Steam Deck 圖形預設 (`SteamDeckQualityValue = 6`)
- 停用 `AtSSAORenderer`、`AtMotionBlurRenderer`、色差與暗角。
- 陰影調整為 `1024px` / `2` 級聯 / `35m`，停用點光源陰影。
- 單物件動態光源上限 `4`（原版 `8`），`16x` 各向異性過濾，`LOD Bias 1.0`。
- 抑制冗餘日誌、限制 `UnloadUnusedAssets`（`180s`）、動態移動混合時間修正（`6.0 / Hz`），並阻擋 Wine 11.0 / Gamescope 下的異常 `ExclusiveFullScreen` 切換。

### 多語言 `肉感林檎` 開關與 Sidecar 重新導向
- 在 *系統 → 設定 → 遊戲性* 新增 `(ePcConfigType)100`（支援全部 9 種語言）。
- Hook `AssetBundle.LoadFromFile*` 將林檎相關檔案重新導向至 `BepInEx/plugins/SH2DeckPerf_DumpyRingo/`，原版檔案保持 100% 不變。
- 即時重載使用 `UnloadAssetBundle(false)` / `AssetBundle.Unload(false)`，避免銷毀戰鬥/快取池中的材質與網格。

## 2. 本機 AssetBundle 修補工具 (`patch_all.py`)
- 不散佈任何受版權保護的遊戲資產；本機透過 `UnityPy` + `Pillow` 產生。
- **2D UI Mipmaps (`--ui-mipmaps`)：** 自動備份至 `SH2DeckPerf_backups/ui/`，為 `BC7`/`DXT5`/`DXT1`（`mipCount == 1`）產生預乘 Alpha BOX Mipmap，並啟用 Trilinear + `4x` 各向異性過濾。
- **`Dumpy Ringo` Sidecar (`--dumpy-ringo`)：** 套用 `edited_meshes_compact.json.gz`（48.5 KB）、修補 `body_ms` 的 **Stream 2** 骨骼權重、同步至 `pc001_dress01_model` 並套用 `idle_arm_deltas.json`（1.9 KB）。

## 3. Steam 整合 (`localconfig.vdf`)
- Linux 下自動執行 `steam -shutdown`、備份 `.sh2deckperf.bak`，並為 AppID `1777620` 寫入 `WINEDLLOVERRIDES="winhttp=n,b" %command%`。Windows 下原生載入，無需啟動選項。

## 4. 建置 (Python 3 + GTK 3 AppImage / Tkinter EXE)
- Linux/SteamOS：Python 3 + 原生 GTK 3 AppImage（約 1.2 MB）。Windows：Tkinter/PyInstaller EXE。
- 執行 `git tag v1.0.0 && git push --tags` 即可透過 GitHub Actions 自動建置 Windows `.exe` 與 Linux 執行檔。
