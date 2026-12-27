#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
export DOTNET_ROOT="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet/libexec}"

mkdir -p "$HOME/Documents/hakchi/dumps"
OUT="$HOME/Documents/hakchi/dumps/kernel-$(date +%Y%m%d-%H%M%S).bin"

exec "$ROOT/hakchi" fel dump \
  --fes "$ROOT/vendor/fes1.bin" \
  --uboot "$ROOT/vendor/hmod/boot/uboot.bin" \
  --out "$OUT" \
  "$@"
