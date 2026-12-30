#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCRATCH_DIR="/tmp/sh2deckperf_appimage_build"
APPDIR="$SCRATCH_DIR/SH2DeckPerf.AppDir"
APPIMAGETOOL="${APPIMAGETOOL:-/tmp/appimagetool-x86_64.AppImage}"
OUT_DIR="$ROOT_DIR/dist"
OUT_APPIMAGE="$OUT_DIR/SH2DeckPerf-Installer-Linux-x64.AppImage"

rm -rf "$SCRATCH_DIR"
mkdir -p "$APPDIR/usr/share/sh2deckperf" "$OUT_DIR"

cp -r "$ROOT_DIR/installer" "$APPDIR/usr/share/sh2deckperf/"
rm -rf "$APPDIR/usr/share/sh2deckperf/installer/packaging"
cp -r "$ROOT_DIR/assets" "$APPDIR/usr/share/sh2deckperf/"
find "$APPDIR" -name "__pycache__" -type d -exec rm -rf {} +

cat > "$APPDIR/AppRun" <<'EOF'
#!/usr/bin/env bash
HERE="$(dirname "$(readlink -f "${0}")")"
export PYTHONPATH="$HERE/usr/share/sh2deckperf${PYTHONPATH:+:$PYTHONPATH}"
exec python3 -m installer "$@"
EOF
chmod +x "$APPDIR/AppRun"

cat > "$APPDIR/sh2deckperf-installer.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=SH2DeckPerf Installer
Comment=Unofficial Steam Deck Performance & UI Mod Installer for Soul Hackers 2
Exec=AppRun
Icon=sh2deckperf-installer
Categories=Utility;
Terminal=false
EOF

cp "$ROOT_DIR/installer/assets/app_icon.png" "$APPDIR/sh2deckperf-installer.png"
cp "$APPDIR/sh2deckperf-installer.png" "$APPDIR/.DirIcon"

if command -v desktop-file-validate >/dev/null 2>&1; then
    desktop-file-validate "$APPDIR/sh2deckperf-installer.desktop"
fi

if [ ! -x "$APPIMAGETOOL" ]; then
    echo "[*] Downloading appimagetool..."
    curl -fL "https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage" -o "$APPIMAGETOOL"
    chmod +x "$APPIMAGETOOL"
fi

ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 "$APPIMAGETOOL" "$APPDIR" "$OUT_APPIMAGE.tmp"
chmod +x "$OUT_APPIMAGE.tmp"
mv -f "$OUT_APPIMAGE.tmp" "$OUT_APPIMAGE"
rm -rf "$SCRATCH_DIR"
ls -lh "$OUT_APPIMAGE"
echo "[+] Created AppImage: $OUT_APPIMAGE"
