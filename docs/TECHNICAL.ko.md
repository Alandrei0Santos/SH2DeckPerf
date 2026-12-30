[English](../TECHNICAL.md) | [日本語](TECHNICAL.ja.md) | [Español](TECHNICAL.es.md) | [Français](TECHNICAL.fr.md) | [Italiano](TECHNICAL.it.md) | [Deutsch](TECHNICAL.de.md) | **한국어** | [简体中文](TECHNICAL.zh-CN.md) | [繁體中文](TECHNICAL.zh-TW.md)

# SH2DeckPerf — 기술 문서 (`v1.0.0`)

## 1. 런타임 플러그인 (`SH2DeckPerf.dll`)
- **프레임워크:** BepInEx 6 Unity IL2CPP (`6.0.0-be.652`, commit `8621f84`) / Unity `2020.3.24f1`.
- **대상:** `SOUL HACKERS2.exe` / `GameAssembly.dll` (비난독화 메서드 HarmonyX 후킹).

### Steam Deck 그래픽 프리셋 (`SteamDeckQualityValue = 6`)
- `AtSSAORenderer`, `AtMotionBlurRenderer`, 색수차, 비네트 비활성화.
- 그림자 `1024px` / `2` 캐스케이드 / `35m`, 포인트 그림자 비활성화.
- 오브젝트당 동적 조명 `4`개 제한(기본 `8`), `16x` 비등방성 필터링, `LOD Bias 1.0`.
- 로그 억제, `UnloadUnusedAssets` 제한(`180s`), 주사율 기반 이동 블렌드 보정(`6.0 / Hz`), Wine 11.0 / Gamescope `ExclusiveFullScreen` 차단.

### 다국어 `빵빵 링고` 토글 및 사이드카 리다이렉트
- `(ePcConfigType)100`을 *시스템 → 설정 → 게임플레이*에 추가(전체 9개 언어 지원).
- `AssetBundle.LoadFromFile*` 후킹으로 `BepInEx/plugins/SH2DeckPerf_DumpyRingo/` 경로로 리다이렉트하며 원본 파일은 건드리지 않습니다.
- 라이브 리로드 시 `UnloadAssetBundle(false)` / `AssetBundle.Unload(false)`를 사용해 전투 중 머티리얼 손실을 방지합니다.

## 2. 로컬 AssetBundle 패처 (`patch_all.py`)
- 저작권 보호 에셋 미포함; `UnityPy` + `Pillow`로 로컬 생성.
- **2D UI 밉맵 (`--ui-mipmaps`):** `SH2DeckPerf_backups/ui/`에 백업 후 `BC7`/`DXT5`/`DXT1` (`mipCount == 1`) 텍스처에 프리멀티플라이드 알파 BOX 밉맵 + Trilinear + `4x` 이방성 적용.
- **`Dumpy Ringo` 사이드카 (`--dumpy-ringo`):** `edited_meshes_compact.json.gz`(48.5 KB), `body_ms`의 **Stream 2** 본 웨이트 패치, `pc001_dress01_model` 복제, `idle_arm_deltas.json`(1.9 KB) 적용.

## 3. Steam 연동 (`localconfig.vdf`)
- Linux에서 `steam -shutdown` 후 `.sh2deckperf.bak` 백업을 생성하고 AppID `1777620`에 `WINEDLLOVERRIDES="winhttp=n,b" %command%`를 설정합니다. Windows에서는 필요하지 않습니다.

## 4. 빌드 (Python 3 + GTK 3 AppImage / Tkinter EXE)
- Linux/SteamOS: Python 3 + 네이티브 GTK 3 AppImage(약 1.2 MB). Windows: Tkinter/PyInstaller EXE.
- `git tag v1.0.0 && git push --tags`로 GitHub Actions에서 Windows `.exe` 및 Linux 바이너리를 자동 빌드합니다.
