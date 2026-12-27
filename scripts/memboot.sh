#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
export DOTNET_ROOT="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet/libexec}"

exec "$ROOT/hakchi" fel memboot \
  --boot "$ROOT/vendor/hmod/boot/boot-clover.img" \
  --fes "$ROOT/vendor/fes1.bin" \
  --uboot "$ROOT/vendor/hmod/boot/uboot.bin" \
  "$@"
