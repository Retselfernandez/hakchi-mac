#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [[ -z "${DOTNET_ROOT:-}" && -d /opt/homebrew/opt/dotnet/libexec ]]; then
  export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
fi

exec "$ROOT/hakchi" fel memboot \
  --boot "$ROOT/vendor/hmod/boot/boot-clover.img" \
  --fes "$ROOT/vendor/fes1.bin" \
  --uboot "$ROOT/vendor/hmod/boot/uboot.bin" \
  "$@"
