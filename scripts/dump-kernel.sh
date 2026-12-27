#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [[ -z "${DOTNET_ROOT:-}" && -d /opt/homebrew/opt/dotnet/libexec ]]; then
  export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
fi

mkdir -p "$HOME/Documents/hakchi/dumps"
OUT="$HOME/Documents/hakchi/dumps/kernel-$(date +%Y%m%d-%H%M%S).bin"

exec "$ROOT/hakchi" fel dump \
  --fes "$ROOT/vendor/fes1.bin" \
  --uboot "$ROOT/vendor/hmod/boot/uboot.bin" \
  --out "$OUT" \
  "$@"
