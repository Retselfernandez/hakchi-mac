#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
APP="$ROOT/ui/HakchiMac.app"

DEMO=0
[[ "${1:-}" == "--demo" ]] && DEMO=1

if [[ ! -d "$APP" ]]; then
  "$ROOT/scripts/build-app.sh"
fi

HAKCHI_DEMO="$DEMO" exec "$APP/Contents/MacOS/HakchiMac"
