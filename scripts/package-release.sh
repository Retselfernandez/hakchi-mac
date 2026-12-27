#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [[ -z "${DOTNET_ROOT:-}" && -d /opt/homebrew/opt/dotnet/libexec ]]; then
  export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
fi
cd "$ROOT"

VERSION="${1:-$(date +%Y%m%d)}"
ARCHIVE="$ROOT/dist/hakchi-mac-$VERSION.zip"

./hakchi payload verify
./scripts/build-app.sh

PARENT="$(mktemp -d)"
trap 'rm -rf "$PARENT"' EXIT
STAGE="$PARENT/hakchi-mac-$VERSION"
mkdir -p "$STAGE"
cp -R "$ROOT/ui/HakchiMac.app" "$STAGE/"
cp "$ROOT/README.md" "$ROOT/README.es.md" "$ROOT/LICENSE" "$ROOT/NOTICE" "$STAGE/"
for doc in USER_GUIDE.md RECOVERY.md COMPATIBILITY.md CONSOLE_TESTS.md ROADMAP.md AUDIT.md MEMORIA.md DEVELOPMENT.md; do
  cp "$ROOT/docs/$doc" "$STAGE/"
done

mkdir -p "$ROOT/dist"
rm -f "$ARCHIVE" "$ARCHIVE.sha256"
ditto -c -k --sequesterRsrc --keepParent "$STAGE" "$ARCHIVE"
shasum -a 256 "$ARCHIVE" > "$ARCHIVE.sha256"

echo "OK  $ARCHIVE"
echo "OK  $ARCHIVE.sha256"
