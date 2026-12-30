"""Build the offline review from named, unmodified native PNG captures only."""

import argparse
import csv
from hashlib import sha256
from html import escape
from io import StringIO
from pathlib import Path
import struct
from zipfile import ZipFile, ZIP_STORED


def bundle(folder: Path, manifest: Path, album: Path):
    root = folder.resolve(strict=True)
    index = StringIO()
    table = csv.writer(index, lineterminator="\n")
    table.writerow(["view", "revision", "language", "size", "source", "copy", "sha256", "note"])
    photos = {}
    sections = []
    with manifest.open(encoding="utf-8", newline="") as src:
        for i, row in enumerate(csv.DictReader(src), 1):
            title = escape(row["view"])
            figures = []
            paired = bool(row["before"])
            for state in ("before", "after"):
                if not paired and state == "before":
                    continue
                path = (root / row[state]).resolve(strict=True)
                name = path.relative_to(root)
                if path.suffix != ".png" or not path.is_file():
                    raise ValueError(f"Expect a native PNG for {name}")
                raw = path.read_bytes()
                if raw[:8] != b"\x89PNG\r\n\x1a\n" or raw[12:16] != b"IHDR":
                    raise ValueError(f"Bad PNG {name}")
                w, h = struct.unpack(">II", raw[16:24])
                if min(w, h) < 720:
                    raise ValueError(f"Need the original capture for {name}")
                dimensions = f"{w}×{h}"
                rev = row[state + "_rev"]
                if len(rev) < 8 or any(c not in "0123456789abcdef" for c in rev):
                    raise ValueError(f"Missing Git reference for {name}")
                target = f"frames/{i:02d}-{state}.png"
                photos[target] = raw
                label = ("До" if state == "before" else "После") if paired else "Проверка"
                caption = f'{label} · {rev} · {escape(row["lang"])} · {dimensions}'
                figures.append(f'<figure><a href="{target}"><img loading="lazy" src="{target}" '
                               f'alt="{title} · {caption}"></a><figcaption>{caption}</figcaption></figure>')
                table.writerow([row["view"], rev, row["lang"], dimensions, name, target,
                                sha256(raw).hexdigest(), row["note"]])
            sections.append(f'<section><h2>{i:02d} / {title}</h2><p>{escape(row["note"])}</p>'
                            + '<div>' + "".join(figures) + '</div></section>')
    if not photos:
        raise ValueError("Empty manifest")
    html = """<!doctype html><html lang="ru"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>TERRACE · Phase 9.1</title>
<style>
body{margin:3vw;background:#161c20;color:#eeede5;font:17px/1.5 system-ui}
h1,h2{font-family:Georgia,serif;font-weight:normal;margin-bottom:0}
section{margin-top:2rem;border-top:2px solid #a84243;padding-bottom:1rem}
div{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(520px,100%),1fr));gap:18px}
figure{margin:0}img{width:100%;height:auto}figcaption,a{color:#f3ce89}p{max-width:90ch}
a:focus-visible{outline:3px solid #f3ce89}
</style><main><h1>TERRACE / Phase 9.1</h1>
<p>Внутренний просмотр · Godot, macOS Intel. Нажмите на кадр, чтобы открыть оригинал.
В парных сценах сопоставляйте действия и оплаченные версии. Момент анимации может различаться.
<a href="index.csv">Реестр и контрольные суммы</a>.</p>""" + "".join(sections) + "</main></html>"
    with ZipFile(album, "x", ZIP_STORED) as out:
        out.writestr("index.html", html)
        out.writestr("index.csv", index.getvalue())
        for key, raw in photos.items():
            out.writestr(key, raw)
    with ZipFile(album) as check:
        if check.testzip() is not None or any(check.read(key) != data for key, data in photos.items()):
            raise ValueError("Archive differs from captures")
    print(f"{len(photos)} PNG · {album.stat().st_size} bytes · {sha256(album.read_bytes()).hexdigest()}")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("folder", type=Path)
    cli.add_argument("manifest", type=Path)
    cli.add_argument("album", type=Path)
    args = cli.parse_args()
    bundle(args.folder, args.manifest, args.album)
