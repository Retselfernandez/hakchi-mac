#!/usr/bin/env python3
"""Sincroniza los juegos seleccionados de la biblioteca con la consola.

Requiere que la consola esté en el kernel de RAM (memboot) con Clovershell activo.
Escribe en la partición de datos (nandc) la estructura que espera la UI de hakchi:

    hakchi/games/<sftype>-<sfregion>/<code>/<code>.desktop
                                              <code>.nes
                                              <code>.png

Uso:
    python3 scripts/sync-games.py --dry-run
    python3 scripts/sync-games.py
    python3 scripts/sync-games.py --only-originals

Notas:
- Requiere que la consola esté en el kernel de RAM (memboot) con Clovershell.
- Sube también los .desktop de los juegos originales del release para que la
  UI no los oculte al montar /var/games sobre hakchi/games/<region>.
"""
import argparse, io, json, pathlib, re, subprocess, tarfile, zipfile, zlib

HOME = pathlib.Path.home()
ROMS = HOME / "Documents/hakchi/roms"
SELECTION = HOME / "Library/Application Support/hakchi/selection.json"

def sh(cmd, check=True, capture=True):
    r = subprocess.run(cmd, shell=True, text=True, capture_output=capture)
    if check and r.returncode != 0:
        raise SystemExit(f"falló: {cmd}\n{r.stdout}\n{r.stderr}")
    return r.stdout.strip() if capture else ""

def clover_cmd(cmd):
    return sh(f"cd {pathlib.Path(__file__).resolve().parent.parent} && ./hakchi clover exec {json.dumps(cmd)}")

def code_for(crc):
    letters = "".join(chr(ord("A") + ((crc >> (5 * i)) % 26)) for i in range(5))
    return f"CLV-H-{letters}"

def clean_title(name):
    t = re.sub(r"\([^)]*\)|\[[^\]]*\]", "", name)
    t = t.replace("_", " ").strip()
    return re.sub(r"\s+", " ", t)

def desktop_text(code, title):
    return (
        "[Desktop Entry]\n"
        "Type=Application\n"
        f"Exec=/bin/clover-kachikachi-wr /var/games/{code}/{code}.nes  --guest-overscan-dimensions 0,0,9,3 --initial-fadein-durations 3,2 --volume 75 --enable-armet \n"
        f"Path=/var/saves/{code}\n"
        f"Name={title}\n"
        "CePrefix=\n"
        f"Icon=/var/games/{code}/{code}.png\n"
        "\n"
        "[X-CLOVER Game]\n"
        f"Code={code}\n"
        "TestID=0\n"
        "ID=0\n"
        "Players=1\n"
        "Simultaneous=0\n"
        "ReleaseDate=\n"
        "SaveCount=0\n"
        f"SortRawTitle={title.lower()}\n"
        "SortRawPublisher=\n"
        "Copyright=\n"
        "\n"
        "[m2engage]\n"
        "regionTag=\n"
        "sortRawGenre=\n"
        "index=\n"
        "demo_time=\n"
        "country=\n"
        "\n"
        "[Description]\n"
        "Text = \n"
    )

REPO = pathlib.Path(__file__).resolve().parent.parent

def load_originals(region):
    """Devuelve [(code, desktop_bytes)] de los juegos originales del release."""
    zp = REPO / "vendor" / "hakchi2-ce-3.9.3-portable.zip"
    with zipfile.ZipFile(zp) as z:
        names = [n for n in z.namelist() if n.replace("\\", "/").endswith("data/desktop_entries.tar")]
        data = z.read(names[0])
    out = []
    with tarfile.open(fileobj=io.BytesIO(data)) as tf:
        for m in tf.getmembers():
            if not m.isfile():
                continue
            parts = m.name.replace("\\", "/").strip("./").split("/")
            if len(parts) == 2 and parts[0] == region and parts[1].endswith(".desktop"):
                out.append((parts[1][:-len(".desktop")], tf.extractfile(m).read()))
    return out

def upload_originals(region, clover_cmd, sh):
    originals = load_originals(region)
    if not originals:
        print(f"  no hay originales para {region} en el release")
        return
    tmp = pathlib.Path("/tmp/sync-games/originals")
    tmp.mkdir(parents=True, exist_ok=True)
    codes = [c for c, _ in originals]
    for i in range(0, len(codes), 8):
        dirs = " ".join(f"/tmp/nandc/hakchi/games/{region}/{c}" for c in codes[i:i+8])
        clover_cmd(f"mkdir -p {dirs}")
    ok = 0
    for code, content in originals:
        local = tmp / f"{code}.desktop"
        local.write_bytes(content)
        r = sh(f"cd {REPO} && ./hakchi clover upload {json.dumps(str(local))} {json.dumps(f'/tmp/nandc/hakchi/games/{region}/{code}/{code}.desktop')}", check=False)
        if "OK" in r:
            ok += 1
    print(f"  originales subidos: {ok}/{len(originals)}")

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--only-originals", action="store_true", help="solo sube los 30 juegos originales")
    ap.add_argument("--region", default=None, help="p.ej. nes-usa (se autodetecta)")
    args = ap.parse_args()

    ids = []
    if not args.only_originals:
        if not SELECTION.exists():
            raise SystemExit(f"no hay selección en {SELECTION}")
        ids = json.loads(SELECTION.read_text())["ids"]
        print(f"seleccionados: {len(ids)}")

    region = args.region
    if not args.dry_run:
        try:
            region = clover_cmd("hakchi eval 'echo \"$sftype-$sfregion\"'").splitlines()[-1].strip()
            if not re.match(r"^(nes|snes|hvcj|md)-", region):
                region = None
        except SystemExit:
            region = None
        region = region or "nes-usa"
        clover_cmd("mkdir -p /tmp/nandc; mount /dev/nandc /tmp/nandc 2>/dev/null; true")
        print(f"región destino: {region}")

    for gid in ([] if args.only_originals else ids):
        rom = ROMS / gid
        if not rom.exists():
            print(f"  FALTA rom: {rom}")
            continue
        base = rom.stem
        title = clean_title(base)
        crc = zlib.crc32(rom.read_bytes()) & 0xFFFFFFFF
        code = code_for(crc)
        cover = None
        for ext in (".jpg", ".jpeg", ".png", ".webp"):
            c = ROMS / "covers" / (base + ext)
            if c.exists():
                cover = c
                break
        print(f"  {title:34} code={code} crc={crc:08x} cover={cover.name if cover else 'NO'}")

        if args.dry_run:
            continue

        tmp = pathlib.Path("/tmp/sync-games") / code
        tmp.mkdir(parents=True, exist_ok=True)
        desktop = tmp / f"{code}.desktop"
        desktop.write_text(desktop_text(code, title))
        target = f"/tmp/nandc/hakchi/games/{region}/{code}"

        clover_cmd(f"mkdir -p {target}")
        for local, remote in ((desktop, f"{target}/{code}.desktop"), (rom, f"{target}/{code}.nes")):
            r = sh(f"cd {pathlib.Path(__file__).resolve().parent.parent} && ./hakchi clover upload {json.dumps(str(local))} {json.dumps(remote)}", check=False)
            print(f"    upload {remote}: {r.splitlines()[-1] if r else 'ok'}")
        if cover:
            png = tmp / f"{code}.png"
            subprocess.run(["sips", "-Z", "512", "-s", "format", "png", str(cover), "--out", str(png)], capture_output=True)
            r = sh(f"cd {pathlib.Path(__file__).resolve().parent.parent} && ./hakchi clover upload {json.dumps(str(png))} {json.dumps(f'{target}/{code}.png')}", check=False)
            print(f"    upload cover: {r.splitlines()[-1] if r else 'ok'}")

    if args.dry_run:
        print(f"  originales disponibles para {args.region or 'nes-usa'}: {len(load_originals(args.region or 'nes-usa'))}")
        return

    # Siempre subimos los originales: al montar /var/games la UI solo ve
    # hakchi/games/<region>, y sin sus .desktop desaparecerían los 30 juegos.
    print(f"subiendo originales ({region})…")
    upload_originals(region, clover_cmd, sh)

    print(clover_cmd("sync; umount /tmp/nandc; echo sync-ok"))

if __name__ == "__main__":
    main()
