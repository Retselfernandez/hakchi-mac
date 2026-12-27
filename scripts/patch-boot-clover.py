#!/usr/bin/env python3
"""Genera un boot.img con Clovershell habilitado a partir del boot.img de hakchi.

El hmod v1.0.4-126 trae en su ramdisk (hakchi/script/config) una línea final
`cf_clovershell='n'` que desactiva Clovershell aunque la cmdline pida
`hakchi-clovershell`. Este script la cambia a cf_clovershell='y' (mismos bytes, mismo tamaño)
y reconstruye el Android bootimg con el nuevo ramdisk.

Uso: python3 scripts/patch-boot-clover.py [origen] [destino]
"""
import lzma, struct, hashlib, sys, pathlib

SRC = pathlib.Path("vendor/hmod/boot/boot.img")
DST = pathlib.Path("vendor/hmod/boot/boot-clover.img")

def align4(x): return (x + 3) & ~3
def align_page(x, page): return (x + page - 1) // page * page

def patch_cpio(raw: bytes) -> bytes:
    data = bytearray(raw)
    i = 0
    found = False
    while i + 110 <= len(data) and data[i:i+6] == b"070701":
        hdr = data[i:i+110]
        vals = [int(hdr[6+j*8:14+j*8], 16) for j in range(13)]
        filesize, namesize = vals[6], vals[11]
        name = bytes(data[i+110:i+110+namesize-1]).decode(errors="ignore")
        data_start = align4(i + 110 + namesize)
        if name.endswith("hakchi/script/config"):
            body = bytes(data[data_start:data_start+filesize])
            marker = b"cf_clovershell='n'"
            pos = body.rfind(marker)
            if pos < 0:
                raise SystemExit("no se encontró cf_clovershell='n'")
            new_body = body[:pos] + b"cf_clovershell='y'" + body[pos+len(marker):]
            data[data_start:data_start+filesize] = new_body
            found = True
        elif name.endswith("p7100_preinit"):
            body = bytes(data[data_start:data_start+filesize])
            marker = b"clovershellActive || "
            pos = body.find(marker)
            if pos >= 0:
                new_body = body[:pos] + b" " * len(marker) + body[pos+len(marker):]
                data[data_start:data_start+filesize] = new_body
                found = True
        i = align4(data_start + filesize)
    if not found:
        raise SystemExit("no se encontró la entrada hakchi/script/config en el cpio")
    return bytes(data)

def main():
    src = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else SRC
    dst = pathlib.Path(sys.argv[2]) if len(sys.argv) > 2 else DST

    d = src.read_bytes()
    if d[:8] != b"ANDROID!":
        raise SystemExit("no es un Android bootimg")

    ksize, kaddr, rsize, raddr = struct.unpack_from("<4I", d, 8)
    ssize = struct.unpack_from("<I", d, 24)[0]
    page = struct.unpack_from("<I", d, 36)[0]

    ramdisk = d[page + align_page(ksize, page): page + align_page(ksize, page) + rsize]
    second = d[page + align_page(ksize, page) + align_page(rsize, page):][:ssize]

    cpio = lzma.decompress(ramdisk, format=lzma.FORMAT_XZ)
    cpio = patch_cpio(cpio)
    new_ramdisk = lzma.compress(cpio, format=lzma.FORMAT_XZ, check=lzma.CHECK_CRC32, preset=6)

    header = bytearray(d[:page])
    struct.pack_into("<I", header, 16, len(new_ramdisk))

    kernel = d[page:page+ksize]
    h = hashlib.sha1()
    h.update(kernel); h.update(new_ramdisk); h.update(second)
    header[576:608] = h.digest() + b"\0" * (32 - h.digest_size)

    out = bytearray(header)
    out += kernel + b"\0" * (align_page(len(kernel), page) - len(kernel))
    out += new_ramdisk + b"\0" * (align_page(len(new_ramdisk), page) - len(new_ramdisk))
    if second:
        out += second + b"\0" * (align_page(len(second), page) - len(second))

    dst.parent.mkdir(parents=True, exist_ok=True)
    dst.write_bytes(out)
    print(f"OK {dst} · kernel {len(kernel)} · ramdisk {len(new_ramdisk)} · page {page} · total {len(out)}")

if __name__ == "__main__":
    main()
