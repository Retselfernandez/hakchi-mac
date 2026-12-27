#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

HTML="$ROOT/ui/app.html"

grep -q 'name="hakchi-token" content="__HAKCHI_TOKEN__"' "$HTML" \
  || { echo "FAIL  falta meta token placeholder" >&2; exit 1; }
grep -q 'id="libSync"' "$HTML" || { echo "FAIL  falta botón libSync" >&2; exit 1; }
grep -q 'id="modalSync"' "$HTML" || { echo "FAIL  falta modalSync" >&2; exit 1; }
grep -q 'X-Hakchi-Token' "$HTML" || { echo "FAIL  JS no envía X-Hakchi-Token" >&2; exit 1; }
grep -q "state === 'error'" "$HTML" || { echo "FAIL  falta estado de error en UI" >&2; exit 1; }

python3 - "$HTML" "$TMP/app.js" <<'PY'
import re, sys
html = open(sys.argv[1], encoding="utf-8").read()
m = re.search(r"<script>(.*)</script>", html, re.S)
if not m:
    raise SystemExit("no se encontró <script>")
open(sys.argv[2], "w", encoding="utf-8").write(m.group(1))
PY

node --check "$TMP/app.js"
echo "UI: estructura y JavaScript OK"
