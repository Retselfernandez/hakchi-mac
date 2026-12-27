#!/usr/bin/env python3
"""Limpia duplicados y dumps malos de una carpeta de ROMs.

Agrupa por titulo normalizado y conserva la mejor version:
  [!] > sin bad/overdump > sin traduccion > sin proto > PRG0 > US

El resto se MUEVE a una carpeta de cuarentena (no se borra) y se escribe un CSV
con el motivo.

Uso:
  python3 scripts/dedupe-roms.py --dry-run
  python3 scripts/dedupe-roms.py
"""
import argparse, csv, os, re, shutil, sys, unicodedata

def norm(text: str) -> str:
    text = re.sub(r"\([^)]*\)|\[[^\]]*\]", " ", text)
    text = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode()
    text = text.lower().replace("&", " and ").replace("_", " ")
    text = re.sub(r"[^a-z0-9]+", " ", text)
    return " ".join(sorted(w for w in text.split() if w))

def kind(name: str) -> str:
    if re.search(r"\[b[0-9a-z]*\]", name): return "bad_dump"
    if re.search(r"\[o[0-9a-z]*\]", name): return "overdump"
    if re.search(r"\[T[-+]", name): return "traduccion"
    if re.search(r"\[p[0-9a-z]*\]", name): return "proto"
    return "ok"

def quality(name: str) -> tuple:
    k = kind(name)
    score = 0
    if "[!" in name: score += 100
    if k == "ok": score += 40
    if k == "traduccion": score -= 30
    if k == "proto": score -= 20
    if k == "overdump": score -= 40
    if k == "bad_dump": score -= 60
    if "(PRG1)" in name: score += 5
    elif "(PRG0)" in name: score += 4
    m = re.search(r"\(Rev (\d+)\)", name)
    if m: score += 2 + int(m.group(1))
    if re.search(r"\((U|USA)\)", name): score += 4
    return (score, -len(name), name)

def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--dir", default=os.path.expanduser("~/Documents/hakchi/roms/nes/us-curated"))
    ap.add_argument("--quarantine", default=os.path.expanduser("~/Documents/hakchi/roms/_cuarentena"))
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()

    files = sorted(f for f in os.listdir(args.dir) if f.lower().endswith(".nes"))
    groups = {}
    for f in files:
        groups.setdefault(norm(f), []).append(f)

    keep, move = [], []
    for key, items in groups.items():
        items.sort(key=quality, reverse=True)
        keep.append(items[0])
        for f in items[1:]:
            move.append((f, kind(f) if kind(f) != "ok" else "duplicado"))

    print(f"archivos: {len(files)} | grupos: {len(groups)} | conservar: {len(keep)} | mover: {len(move)}")
    from collections import Counter
    print("motivos:", dict(Counter(m for _, m in move)))
    for f, m in move[:12]:
        print(f"  {m:12} {f}")

    if args.dry_run:
        return 0

    os.makedirs(args.quarantine, exist_ok=True)
    report = os.path.join(args.quarantine, "_informe.csv")
    with open(report, "w", newline="") as fh:
        w = csv.writer(fh)
        w.writerow(["archivo", "motivo"])
        for f, m in move:
            w.writerow([f, m])
            shutil.move(os.path.join(args.dir, f), os.path.join(args.quarantine, f))

    print(f"movidos a {args.quarantine}")
    return 0

if __name__ == "__main__":
    sys.exit(main())
