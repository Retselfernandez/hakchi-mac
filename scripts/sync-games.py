#!/usr/bin/env python3
"""Compatibilidad: delega en `./hakchi sync` (motor C# compartido con la app).

Uso:
    python3 scripts/sync-games.py --dry-run
    python3 scripts/sync-games.py
    python3 scripts/sync-games.py --only-originals
"""
import pathlib
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
raise SystemExit(subprocess.call([str(ROOT / "hakchi"), "sync", *sys.argv[1:]]))
