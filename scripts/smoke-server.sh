#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [[ -z "${DOTNET_ROOT:-}" && -d /opt/homebrew/opt/dotnet/libexec ]]; then
  export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
fi

TMP="$(mktemp -d)"
PORT="$(python3 -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1",0)); print(s.getsockname()[1]); s.close()')"
SERVER="$ROOT/src/hakchi-server/bin/Release/net11.0/hakchi-server.dll"
LOG="$TMP/server.log"
mkdir -p "$TMP/home"

if [[ ! -f "$SERVER" ]]; then
  echo "falta compilar hakchi-server ($SERVER)" >&2
  exit 1
fi

HOME="$TMP/home" dotnet "$SERVER" --demo --port "$PORT" >"$LOG" 2>&1 &
PID=$!

cleanup() {
  kill "$PID" 2>/dev/null || true
  wait "$PID" 2>/dev/null || true
  rm -rf "$TMP"
}
trap cleanup EXIT

BASE="http://127.0.0.1:$PORT"

for _ in $(seq 1 60); do
  if curl -sf "$BASE/api/health" >/dev/null 2>&1; then break; fi
  sleep 0.25
done

fail() { echo "FAIL  $*" >&2; exit 1; }
pass() { echo "PASS  $*"; }

expect_code() {
  local desc="$1" expected="$2"; shift 2
  local code
  code="$(curl -s -o "$TMP/body" -w '%{http_code}' "$@")"
  if [[ "$code" != "$expected" ]]; then
    echo "--- respuesta ($code):" >&2
    cat "$TMP/body" >&2 || true
    echo >&2
    fail "$desc: esperado $expected, obtenido $code"
  fi
  pass "$desc"
}

# --- health / cabeceras / HTML con token ---
expect_code "health" 200 "$BASE/api/health"
grep -q '"ok":true' "$TMP/body" || fail "health sin ok:true"

expect_code "UI sirve HTML" 200 "$BASE/"
grep -q 'name="hakchi-token"' "$TMP/body" || fail "HTML sin meta token"
! grep -q '__HAKCHI_TOKEN__' "$TMP/body" || fail "token placeholder sin reemplazar"
grep -q 'id="libSync"' "$TMP/body" || fail "HTML sin botón libSync"
grep -q 'id="modalSync"' "$TMP/body" || fail "HTML sin modalSync"
TOKEN="$(python3 - "$TMP/body" <<'PY'
import re, sys
html = open(sys.argv[1], encoding="utf-8").read()
m = re.search(r'<meta name="hakchi-token" content="([^"]+)"', html)
print(m.group(1) if m else "")
PY
)"
[[ ${#TOKEN} -ge 16 ]] || fail "token de sesión inválido: '$TOKEN'"
pass "token de sesión embebido (${#TOKEN} chars)"

curl -s -D "$TMP/headers" -o /dev/null "$BASE/" || fail "GET / headers"
grep -qi "content-security-policy: default-src 'self'" "$TMP/headers" || fail "falta CSP"
grep -qi "x-content-type-options: nosniff" "$TMP/headers" || fail "falta nosniff"
grep -qi "x-frame-options: deny" "$TMP/headers" || fail "falta X-Frame-Options"
pass "cabeceras de seguridad"

# --- snapshot / library ---
expect_code "snapshot" 200 "$BASE/api/snapshot"
grep -q '"type":"snapshot"' "$TMP/body" || fail "snapshot sin type"
grep -q '"flowMode":"install"' "$TMP/body" || fail "snapshot sin flowMode"

expect_code "library" 200 "$BASE/api/library"
grep -q '"games"' "$TMP/body" || fail "library sin games"

# --- token obligatorio en POST /api/* ---
expect_code "POST sin token -> 403" 403 -X POST "$BASE/api/verify"
grep -q 'forbidden token' "$TMP/body" || fail "cuerpo sin forbidden token"

expect_code "POST token incorrecto -> 403" 403 -X POST \
  -H "X-Hakchi-Token: 00000000000000000000000000000000" "$BASE/api/verify"

expect_code "POST Origin cruzado -> 403" 403 -X POST \
  -H "X-Hakchi-Token: $TOKEN" -H "Origin: http://evil.example" "$BASE/api/verify"
grep -q 'forbidden origin' "$TMP/body" || fail "cuerpo sin forbidden origin"

expect_code "verify con token -> 200" 200 -X POST -H "X-Hakchi-Token: $TOKEN" "$BASE/api/verify"

# --- confirmación y validación de selección ---
expect_code "install sin confirm -> 400" 400 -X POST \
  -H "X-Hakchi-Token: $TOKEN" -H 'Content-Type: application/json' \
  -d '{"confirm":false}' "$BASE/api/install"
grep -q 'confirm required' "$TMP/body" || fail "install sin confirm required"

expect_code "sync sin confirm -> 400" 400 -X POST \
  -H "X-Hakchi-Token: $TOKEN" -H 'Content-Type: application/json' \
  -d '{"confirm":false}' "$BASE/api/sync"
grep -q 'confirm required' "$TMP/body" || fail "sync sin confirm required"

expect_code "seleccionar vacío" 200 -X POST \
  -H "X-Hakchi-Token: $TOKEN" -H 'Content-Type: application/json' \
  -d '{"ids":[]}' "$BASE/api/library/select"

[[ -f "$TMP/home/Library/Application Support/hakchi/selection.json" ]] \
  || fail "HOME no se aisló: la selección no se escribió en el HOME temporal"
pass "HOME aislado para el smoke test"

expect_code "sync sin selección -> 400" 400 -X POST \
  -H "X-Hakchi-Token: $TOKEN" -H 'Content-Type: application/json' \
  -d '{"confirm":true,"folders":"none","ids":[]}' "$BASE/api/sync"
grep -q 'selecciona al menos un juego' "$TMP/body" || fail "sync vacío sin mensaje"

# --- flujo demo completo: backup -> instalación ---
expect_code "start demo -> 200" 200 -X POST -H "X-Hakchi-Token: $TOKEN" "$BASE/api/start"
STATE=""; TITLE=""
for _ in $(seq 1 80); do
  curl -s "$BASE/api/snapshot" > "$TMP/snap-start.json"
  STATE="$(python3 -c 'import json,sys; d=json.load(open(sys.argv[1])); print(d.get("state",""))' "$TMP/snap-start.json")"
  TITLE="$(python3 -c 'import json,sys; d=json.load(open(sys.argv[1])); print(d.get("title",""))' "$TMP/snap-start.json")"
  [[ "$STATE" == "done" && "$TITLE" == *"Backup completado"* ]] && break
  sleep 0.25
done
[[ "$STATE" == "done" && "$TITLE" == *"Backup completado"* ]] || fail "backup demo no terminó (estado=$STATE, título=$TITLE)"
pass "backup demo completa (parcial, listo para instalar)"

expect_code "install sin confirm -> 400" 400 -X POST \
  -H "X-Hakchi-Token: $TOKEN" -H 'Content-Type: application/json' \
  -d '{"confirm":false}' "$BASE/api/install"

expect_code "install demo -> 200" 200 -X POST \
  -H "X-Hakchi-Token: $TOKEN" -H 'Content-Type: application/json' \
  -d '{"confirm":true}' "$BASE/api/install"
STATE=""; TITLE=""
for _ in $(seq 1 80); do
  curl -s "$BASE/api/snapshot" > "$TMP/snap-install.json"
  STATE="$(python3 -c 'import json,sys; d=json.load(open(sys.argv[1])); print(d.get("state",""))' "$TMP/snap-install.json")"
  TITLE="$(python3 -c 'import json,sys; d=json.load(open(sys.argv[1])); print(d.get("title",""))' "$TMP/snap-install.json")"
  [[ "$STATE" == "done" && "$TITLE" == *"Instalación completa"* ]] && break
  sleep 0.25
done
[[ "$STATE" == "done" && "$TITLE" == *"Instalación completa"* ]] || fail "install demo no terminó (estado=$STATE, título=$TITLE)"
pass "flujo demo de instalación completa (backup -> install -> done)"

# --- flujo demo de sync ---
expect_code "sync demo -> 200" 200 -X POST \
  -H "X-Hakchi-Token: $TOKEN" -H 'Content-Type: application/json' \
  -d '{"confirm":true,"folders":"none","maxPerFolder":30,"ids":["nes/demo.nes"]}' "$BASE/api/sync"
grep -q '"syncing":true' "$TMP/body" || fail "sync sin syncing:true"

STATE=""
for _ in $(seq 1 60); do
  curl -s "$BASE/api/snapshot" > "$TMP/snap.json"
  STATE="$(python3 - "$TMP/snap.json" <<'PY'
import json, sys
d = json.load(open(sys.argv[1], encoding="utf-8"))
print(d.get("state", ""))
PY
)"
  [[ "$STATE" == "done" ]] && break
  sleep 0.25
done
[[ "$STATE" == "done" ]] || fail "sync demo no terminó (estado: $STATE)"
grep -q '"flowMode":"sync"' "$TMP/snap.json" || fail "snapshot final sin flowMode sync"
grep -q '"Juegos sincronizados"' "$TMP/snap.json" || fail "snapshot final sin título de sync"
pass "flujo demo de sync completa (running -> done)"

echo "Servidor: todo OK"
