#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [[ -z "${DOTNET_ROOT:-}" && -d /opt/homebrew/opt/dotnet/libexec ]]; then
  export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
fi
cd "$ROOT"

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

fail() { echo "FAIL  $*" >&2; exit 1; }
pass() { echo "PASS  $*"; }

# --- payloads ---
./hakchi payload verify > "$TMP/payload.log"
clean() { sed $'s/\x1b\\[[0-9;]*m//g' "$1"; }
clean "$TMP/payload.log" > "$TMP/payload.clean"
grep -q "OK fes1.bin" "$TMP/payload.clean" || fail "payload fes1 no verificado"
grep -q "OK boot.img" "$TMP/payload.clean" || fail "payload boot.img no verificado"
grep -q "OK originals.tar" "$TMP/payload.clean" || fail "payload originals.tar no verificado"
pass "manifiesto SHA-256 de 6 payloads"

# --- dry-run NES en lista única (sin biblioteca) ---
: > "$TMP/empty-selection.json"
printf '{"ids":[]}' > "$TMP/empty-selection.json"
./hakchi sync --dry-run --folders none --selection "$TMP/empty-selection.json" \
  --originals vendor/originals.tar > "$TMP/sync-none.log" 2>&1 || {
    cat "$TMP/sync-none.log" >&2; fail "sync dry-run (folders none) falló"; }
grep -q "originales: 30" "$TMP/sync-none.log" || fail "plan sin 30 originales"
grep -q "carpetas: 0" "$TMP/sync-none.log" || fail "plan con carpetas"
pass "dry-run NES en lista única (30 originales, 0 carpetas)"

# --- dry-run NES con carpetas ---
./hakchi sync --dry-run --folders auto --max-per-folder 10 --selection "$TMP/empty-selection.json" \
  --originals vendor/originals.tar > "$TMP/sync-folders.log" 2>&1 || {
    cat "$TMP/sync-folders.log" >&2; fail "sync dry-run (folders auto) falló"; }
grep -Eq "carpetas: [1-9]" "$TMP/sync-folders.log" || fail "folders auto no generó páginas"
grep -q "originales: 30" "$TMP/sync-folders.log" || fail "folders auto sin 30 originales"
pass "dry-run NES con carpetas (30 juegos / máx 10)"

# --- restore (solo lectura / negativa sin --yes) ---
./hakchi restore --list > "$TMP/restore-list.log"
grep -q "Backups disponibles" "$TMP/restore-list.log" || fail "restore --list sin salida esperada"
pass "restore --list"

if ./hakchi restore > "$TMP/restore.log" 2>&1; then
  fail "restore sin --yes no debió devolver 0"
fi
pass "restore sin --yes se niega"

# --- saves / ayuda ---
if ./hakchi saves restore "$TMP/no-existe.tar" --yes > "$TMP/saves.log" 2>&1; then
  fail "saves restore con archivo inexistente no debió devolver 0"
fi
pass "saves restore valida archivo"

./hakchi --help | grep -q "hakchi sync" || fail "ayuda sin comando sync"
./hakchi --help | grep -q "hakchi payload verify" || fail "ayuda sin payload verify"
./hakchi --help | grep -q "hakchi saves backup" || fail "ayuda sin saves backup"
pass "ayuda CLI completa"

echo "CLI: todo OK"
