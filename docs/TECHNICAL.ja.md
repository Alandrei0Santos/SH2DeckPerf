[English](../TECHNICAL.md) | **日本語** | [Español](TECHNICAL.es.md) | [Français](TECHNICAL.fr.md) | [Italiano](TECHNICAL.it.md) | [Deutsch](TECHNICAL.de.md) | [한국어](TECHNICAL.ko.md) | [简体中文](TECHNICAL.zh-CN.md) | [繁體中文](TECHNICAL.zh-TW.md)

# SH2DeckPerf — 技術ドキュメント (`v1.0.0`)

## 1. ランタイムプラグイン (`SH2DeckPerf.dll`)
- **フレームワーク:** BepInEx 6 Unity IL2CPP (`6.0.0-be.652`, commit `8621f84`) / Unity `2020.3.24f1`。
- **対象:** `SOUL HACKERS2.exe` / `GameAssembly.dll`（非難読化メソッドへの HarmonyX フック）。

### Steam Deck グラフィックプリセット (`SteamDeckQualityValue = 6`)
- `AtSSAORenderer` / `AtMotionBlurRenderer` / 色収差 / ヴィネットを無効化。
- シャドウ `1024px` / `2` カスケード / `35m`、ポイントシャドウ無効。
- 動的ライト上限 `4` / オブジェクト（バニラ `8`）、`16x` 異方性フィルタリング、`LOD Bias 1.0`。
- ログ出力抑制、`UnloadUnusedAssets` のスロットリング（`180s` クールダウン）、リフレッシュレート連動の移動ブレンド補正（`6.0 / Hz`）。
- **Gamescope 表示ガード:** `ConfigCtrl.setScreenMode` および `Screen.SetResolution` をフックし、Wine 11.0 / Gamescope 下での不要な `ExclusiveFullScreen` 遷移を抑止。

### 多言語 `デッカリンゴ` トグルとサイドカーリダイレクト
- `(ePcConfigType)100` を *システム → コンフィグ → ゲームプレイ* に追加（全9言語対応：`Jp: デッカリンゴ` / `En: Dumpy Ringo` / `Es: Ringo Caderona` / `Fr: Ringo Pulpeuse` / `It: Ringo Formosa` / `Gr: Pralle Ringo` / `Ko: 빵빵 링고` / `Cn/Tw: 肉感林檎`）。
- `AssetBundle.LoadFromFile*` をフックし、ON 時は `BepInEx/plugins/SH2DeckPerf_DumpyRingo/` へリダイレクト（バニラファイルは無変更）。
- ライブ切替は `UnloadAssetBundle(false)` / `AssetBundle.Unload(false)` を使用してプール/戦闘中のマテリアル破棄を防ぎ、ダンジョン内の武器再装着と Idle アニメーション再同期を実施。

## 2. ローカル AssetBundle パッチャー (`patch_all.py`)
- 著作権保護アセットは一切同梱せず、`UnityPy` + `Pillow` でローカル生成。
- **2D UI ミップマップ (`--ui-mipmaps`):** `Interface/` と `Event/event_bustup_texture4k_*_base_*` を `SH2DeckPerf_backups/ui/` に自動バックアップし、`mipCount == 1` の `BC7`/`DXT5`/`DXT1` にプリマルチプライド・アルファ BOX ミップマップと Trilinear + `4x` 異方性を付与。
- **デッカリンゴ サイドカー (`--dumpy-ringo`):** `edited_meshes_compact.json.gz`（48.5 KB）と `idle_arm_deltas.json`（1.9 KB）を適用し、`body_ms` の Unity Stream 2 ボーンウェイトもパッチ。

## 3. Steam 連携 (`localconfig.vdf`)
- Linux では `steam -shutdown` 後に `.sh2deckperf.bak` を作成し、AppID `1777620` の `LaunchOptions` に `WINEDLLOVERRIDES="winhttp=n,b" %command%` を設定。Windows では不要。

## 4. ビルド (Python 3 + GTK 3 AppImage / Tkinter EXE)
- Linux/SteamOS: Python 3 + ネイティブ GTK 3 AppImage（約 1.2 MB）。Windows: Tkinter/PyInstaller EXE。
- `git tag v1.0.0 && git push --tags` で GitHub Actions が Windows `.exe` と Linux バイナリを自動ビルド。
