#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
APP="$ROOT/ui/HakchiMac.app"
if [[ -z "${DOTNET_ROOT:-}" && -d /opt/homebrew/opt/dotnet/libexec ]]; then
  export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
fi

echo "→ limpiando"
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources/server"

echo "→ compilando shell Swift"
swiftc -O -parse-as-library -framework Cocoa -framework WebKit \
  "$ROOT/ui/HakchiShell.swift" \
  -o "$APP/Contents/MacOS/HakchiMac"

cp "$ROOT/ui/Info.plist" "$APP/Contents/Info.plist"

if [ -f "$ROOT/ui/logo.png" ]; then
  echo "→ icono"
  ICONSET="$ROOT/ui/AppIcon.iconset"
  rm -rf "$ICONSET"
  mkdir -p "$ICONSET"
  gen() { sips -z "$1" "$1" "$ROOT/ui/logo.png" --out "$ICONSET/$2" >/dev/null; }
  gen 16 icon_16x16.png; gen 32 icon_16x16@2x.png
  gen 32 icon_32x32.png; gen 64 icon_32x32@2x.png
  gen 128 icon_128x128.png; gen 256 icon_128x128@2x.png
  gen 256 icon_256x256.png; gen 512 icon_256x256@2x.png
  gen 512 icon_512x512.png; gen 1024 icon_512x512@2x.png
  iconutil -c icns "$ICONSET" -o "$ROOT/ui/AppIcon.icns"
  cp "$ROOT/ui/AppIcon.icns" "$APP/Contents/Resources/AppIcon.icns"
fi

echo "→ publicando core .NET (self-contained, osx-arm64)"
dotnet publish "$ROOT/src/hakchi-server/hakchi-server.csproj" \
  -c Release -r osx-arm64 --self-contained true \
  -o "$APP/Contents/Resources/server" \
  --nologo -v quiet

echo "→ payloads"
mkdir -p "$APP/Contents/Resources/server/payloads"
cp "$ROOT/vendor/fes1.bin" "$APP/Contents/Resources/server/payloads/"
cp "$ROOT/vendor/hmod/boot/uboot.bin" "$APP/Contents/Resources/server/payloads/"
cp "$ROOT/vendor/hmod/boot/boot-clover.img" "$APP/Contents/Resources/server/payloads/boot.img"
cp "$ROOT/vendor/basehmods.tar" "$APP/Contents/Resources/server/payloads/"
cp "$ROOT/vendor/originals.tar" "$APP/Contents/Resources/server/payloads/"
cp "$ROOT/ui/splash.png" "$APP/Contents/Resources/server/payloads/splash.png"
cp "$ROOT/vendor/hakchi.hmod" "$APP/Contents/Resources/server/payloads/hakchi.hmod"

echo "→ firma ad-hoc"
codesign --force --deep --sign - "$APP" 2>/dev/null || true

du -sh "$APP" | awk '{print "→ listo: '$APP' ("$1")"}'
