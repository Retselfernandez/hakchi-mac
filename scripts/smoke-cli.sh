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

# --- SNES (SFROM) y FDS en dry-run ---
mkdir -p "$TMP/roms/nes" "$TMP/roms/snes"
python3 - "$TMP/roms" <<'PY'
import pathlib, struct, sys
root = pathlib.Path(sys.argv[1])
(root / "nes" / "Disk Game (J).fds").write_bytes(b"FDS\x1a" + bytes(12) + bytes(range(32)))
d = bytearray(0x8000)
off = 0x7FC0
d[off:off+21] = b"TEST GAME".ljust(21, b" ")
d[off+21] = 0
d[off+22] = 0
d[off+24] = 1
struct.pack_into("<HH", d, off+28, 0x1234 ^ 0xFFFF, 0x1234)
(root / "snes" / "Test Game (U).sfc").write_bytes(d)
PY
printf '{"ids":["nes/Disk Game (J).fds"]}' > "$TMP/fds-selection.json"
./hakchi sync --dry-run --folders none --library-dir "$TMP/roms" \
  --selection "$TMP/fds-selection.json" --originals vendor/originals.tar \
  > "$TMP/sync-fds.log" 2>&1 || { cat "$TMP/sync-fds.log" >&2; fail "dry-run FDS falló"; }
clean "$TMP/sync-fds.log" > "$TMP/sync-fds.clean"
grep -q "CLV-D-" "$TMP/sync-fds.clean" || fail "FDS sin código CLV-D"
grep -q "añadidos: 1" "$TMP/sync-fds.clean" || fail "FDS no se añadió al plan"
pass "dry-run FDS (cabecera FDS, código CLV-D)"

printf '{"ids":["snes/Test Game (U).sfc"]}' > "$TMP/snes-selection.json"
./hakchi sync --dry-run --region snes-usa --folders none --library-dir "$TMP/roms" \
  --selection "$TMP/snes-selection.json" --originals vendor/originals.tar \
  > "$TMP/sync-snes.log" 2>&1 || { cat "$TMP/sync-snes.log" >&2; fail "dry-run SNES falló"; }
clean "$TMP/sync-snes.log" > "$TMP/sync-snes.clean"
grep -q "CLV-U-" "$TMP/sync-snes.clean" || fail "SNES sin código CLV-U"
grep -q "añadidos: 1" "$TMP/sync-snes.clean" || fail "SNES no se añadió al plan"
grep -q "originales: 21" "$TMP/sync-snes.clean" || fail "SNES sin 21 originales"
pass "dry-run SNES/SFROM (LoROM, código CLV-U, 21 originales)"

# --- splash de arranque ---
./hakchi splash set --dry-run > "$TMP/splash.log" 2>&1 || { cat "$TMP/splash.log" >&2; fail "splash set --dry-run falló"; }
clean "$TMP/splash.log" > "$TMP/splash.clean"
grep -q "1280x720" "$TMP/splash.clean" || fail "splash sin dimensiones esperadas"
grep -q "dry-run" "$TMP/splash.clean" || fail "splash sin aviso dry-run"
if ./hakchi splash set ui/logo.png --dry-run > "$TMP/splash-bad.log" 2>&1; then
  fail "splash con dimensiones incorrectas no debió devolver 0"
fi
grep -q "1280x720" "$TMP/splash-bad.log" || fail "splash inválido sin mensaje de dimensiones"
pass "splash 1280x720 validado y modo dry-run"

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
./hakchi --help | grep -q "hakchi clover backup2" || fail "ayuda sin clover backup2"
./hakchi --help | grep -q "hakchi splash set" || fail "ayuda sin splash set"
pass "ayuda CLI completa"

echo "CLI: todo OK"
