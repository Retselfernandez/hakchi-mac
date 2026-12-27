#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
APP="$ROOT/ui/HakchiMac.app"
ZIP="$ROOT/dist/HakchiMac-notarize.zip"

if [[ -z "${SIGN_IDENTITY:-}" || -z "${APPLE_ID:-}" || -z "${APPLE_TEAM_ID:-}" || -z "${APPLE_APP_PASSWORD:-}" ]]; then
  cat >&2 <<'EOF'
Faltan credenciales Apple para firmar/notarizar. La app actual va firmada ad-hoc.

Uso:
  export SIGN_IDENTITY="Developer ID Application: Tu Nombre (TEAMID)"
  export APPLE_ID="tu@apple.id"
  export APPLE_TEAM_ID="TEAMID"
  export APPLE_APP_PASSWORD="xxxx-xxxx-xxxx-xxxx"   # app-specific password
  ./scripts/notarize.sh

Sin estos datos no se puede ejecutar la notarización; el resto del proyecto
(compilación, tests, package-release.sh y uso local) no los necesita.
EOF
  exit 1
fi

[[ -d "$APP" ]] || "$ROOT/scripts/build-app.sh"
mkdir -p "$ROOT/dist"

echo "→ firmando con Developer ID + hardened runtime"
codesign --force --deep --options runtime --timestamp --sign "$SIGN_IDENTITY" "$APP"
codesign --verify --deep --strict --verbose=2 "$APP"

echo "→ creando zip para notarización"
rm -f "$ZIP"
ditto -c -k --sequesterRsrc --keepParent "$APP" "$ZIP"

echo "→ enviando a notarytool (--wait)"
xcrun notarytool submit "$ZIP" \
  --apple-id "$APPLE_ID" \
  --team-id "$APPLE_TEAM_ID" \
  --password "$APPLE_APP_PASSWORD" \
  --wait

echo "→ grapando ticket"
xcrun stapler staple "$APP"
spctl -a -vv "$APP"

echo "OK  app firmada y notarizada"
