#!/bin/sh
# Builds ShowMe.app (Apple silicon + Intel) and dist/ShowMe-mac.zip. Runs on a Mac, from any folder.
# Usage: sh package.sh [version] [build-number]
set -eu
cd "$(dirname "$0")"
VERSION="${1:-0.1.0}"
BUILD="${2:-1}"

swift build -c release --arch arm64 --arch x86_64
BIN="$(swift build -c release --arch arm64 --arch x86_64 --show-bin-path)/ShowMe"
[ -f "$BIN" ] || BIN=".build/apple/Products/Release/ShowMe"
lipo -info "$BIN"

APP=dist/ShowMe.app
rm -rf dist
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$BIN" "$APP/Contents/MacOS/ShowMe"
cp Resources/Info.plist "$APP/Contents/Info.plist"
plutil -replace CFBundleShortVersionString -string "$VERSION" "$APP/Contents/Info.plist"
plutil -replace CFBundleVersion -string "$BUILD" "$APP/Contents/Info.plist"
plutil -lint "$APP/Contents/Info.plist"
cp ../LICENSE "$APP/Contents/Resources/LICENSE"

# the app icon, made from the same picture as the Windows icon
ICONSET=dist/AppIcon.iconset
mkdir -p "$ICONSET"
for s in 16 32 128 256 512; do
  sips -z "$s" "$s" ../src/icon.png --out "$ICONSET/icon_${s}x${s}.png" >/dev/null
  d=$((s * 2))
  sips -z "$d" "$d" ../src/icon.png --out "$ICONSET/icon_${s}x${s}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/AppIcon.icns"
rm -rf "$ICONSET"

# not notarized: only an ad-hoc signature, so macOS asks once before the first start
codesign --force --deep --sign - "$APP"
codesign --verify --verbose "$APP"

(cd dist && ditto -c -k --keepParent ShowMe.app ShowMe-mac.zip && shasum -a 256 ShowMe-mac.zip > ShowMe-mac.zip.sha256 && cat ShowMe-mac.zip.sha256)
