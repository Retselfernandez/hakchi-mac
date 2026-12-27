#!/usr/bin/env python3
"""Descarga box arts de libretro-thumbnails para los ROMs locales.

- Empareja por titulo normalizado (sin tags, sin acentos, tokens ordenados).
- Prioriza region US/World sobre JP.
- Guarda en covers/<nombre-del-rom>.png (uso local, no se redistribuye).

Uso:
  python3 scripts/fetch-covers.py --dry-run
  python3 scripts/fetch-covers.py
"""
import argparse, concurrent.futures, difflib, json, os, re, sys, unicodedata, urllib.parse, urllib.request

SYSTEMS = {
    "nes": ("libretro-thumbnails/Nintendo_-_Nintendo_Entertainment_System", (".nes", ".fds")),
    "snes": ("libretro-thumbnails/Nintendo_-_Super_Nintendo_Entertainment_System", (".sfc", ".smc")),
}

def norm(text: str) -> str:
    text = re.sub(r"\([^)]*\)|\[[^\]]*\]", " ", text)
    text = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode()
    text = text.lower().replace("&", " and ")
    text = re.sub(r"[^a-z0-9]+", " ", text)
    return " ".join(sorted(w for w in text.split() if w))

def region_score(name: str) -> int:
    n = name.lower()
    score = 0
    if "(usa)" in n or "(us)" in n or "(u)" in n: score += 4
    if "world" in n: score += 3
    if "europe" in n or "(e)" in n: score += 1
    if "japan" in n or "(jp)" in n or "(j)" in n: score -= 3
    if "[b" in n or "beta" in n: score -= 2
    return score

def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--system", choices=sorted(SYSTEMS), default="nes")
    ap.add_argument("--roms", default=None)
    ap.add_argument("--covers", default=os.path.expanduser("~/Documents/hakchi/roms/covers"))
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--cutoff", type=float, default=0.88)
    args = ap.parse_args()

    os.makedirs(args.covers, exist_ok=True)

    repo, extensions = SYSTEMS[args.system]
    tree_url = f"https://api.github.com/repos/{repo}/git/trees/master?recursive=1"
    raw_url = f"https://raw.githubusercontent.com/{repo}/master/"

    if args.roms is None:
        args.roms = os.path.expanduser(f"~/Documents/hakchi/roms/{args.system}")

    print("→ índice de thumbnails…")
    with urllib.request.urlopen(tree_url, timeout=60) as r:
        tree = json.load(r)
    names = [t["path"].split("/", 1)[1] for t in tree.get("tree", []) if t["path"].startswith("Named_Boxarts/") and t["path"].endswith(".png")]
    by_key = {}
    for name in names:
        by_key.setdefault(norm(name[:-4]), []).append(name)
    keys = list(by_key.keys())
    print(f"  {len(names)} box arts · {len(by_key)} títulos normalizados")

    roms = sorted(f for f in os.listdir(args.roms) if f.lower().endswith(extensions))
    print(f"→ {len(roms)} ROMs")

    exact = fuzzy = miss = 0
    matches = []
    misses = []
    for rom in roms:
        base = os.path.splitext(rom)[0]
        key = norm(base)
        chosen = None
        if key in by_key:
            chosen = max(by_key[key], key=region_score)
            exact += 1
        else:
            close = difflib.get_close_matches(key, keys, n=6, cutoff=args.cutoff)
            if close:
                candidates = [n for k in close for n in by_key[k]]
                chosen = max(candidates, key=lambda n: (region_score(n), difflib.SequenceMatcher(None, key, norm(n[:-4])).ratio()))
                fuzzy += 1
            else:
                miss += 1
                misses.append(rom)
        if chosen:
            matches.append((rom, chosen))

    print(f"  exactos {exact} · fuzzy {fuzzy} · sin match {miss}")

    if args.dry_run:
        for rom, thumb in matches[:15]:
            print(f"  {rom}\n    -> {thumb}")
        for rom in misses[:15]:
            print(f"  SIN MATCH: {rom}")
        return 0

    def download(item):
        rom, thumb = item
        dest = os.path.join(args.covers, os.path.splitext(rom)[0] + ".png")
        if os.path.exists(dest):
            return "skip"
        url = raw_url + "Named_Boxarts/" + urllib.parse.quote(thumb)
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "hakchi-mac/0.1"})
            with urllib.request.urlopen(req, timeout=30) as r, open(dest, "wb") as f:
                f.write(r.read())
            return "ok"
        except Exception as e:
            return "err:" + str(e)[:60]

    print("→ descargando…")
    counts = {"ok": 0, "skip": 0, "err": 0}
    with concurrent.futures.ThreadPoolExecutor(max_workers=6) as pool:
        for i, res in enumerate(pool.map(download, matches), 1):
            counts[res.split(":")[0] if res.startswith("err") else res] = counts.get(res.split(":")[0] if res.startswith("err") else res, 0) + 1
            if i % 50 == 0:
                print(f"  {i}/{len(matches)}")

    with open(os.path.join(args.covers, "_sin_caratula.txt"), "w") as f:
        f.write("\n".join(misses))
    print(f"  descargadas {counts.get('ok',0)} · ya existían {counts.get('skip',0)} · errores {counts.get('err',0)}")
    print(f"  sin match: {len(misses)} (lista en covers/_sin_caratula.txt)")
    return 0

if __name__ == "__main__":
    sys.exit(main())
