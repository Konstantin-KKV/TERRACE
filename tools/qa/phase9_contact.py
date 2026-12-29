"""Package a local selection of existing native frames. No player data or new rasters."""
import argparse
import csv
import hashlib
from html import escape
from pathlib import Path
import re
import struct
from zipfile import ZipFile, ZIP_STORED

HERE = Path(__file__).resolve().parent
INDEX = HERE.parents[1] / "docs/qa/PHASE_9_CONTACT.csv"
TEMPLATE = HERE / "phase9_contact.html"


def check(ok, note):
    if not ok:
        raise ValueError(note)


def read_png(root, row):
    rel = Path(row["path"])
    check(not rel.is_absolute() and ".." not in rel.parts and rel.suffix == ".png", "Invalid frame name")
    path = root / rel
    check(path.resolve(strict=True) == path, "Indirect frame path")
    data = path.read_bytes()
    check(data[:8] == b"\x89PNG\r\n\x1a\n" and len(data) == int(row["bytes"])
          and hashlib.sha256(data).hexdigest() == row["sha256"], "Frame changed " + rel.name)
    check(struct.unpack(">II", data[16:24]) == (int(row["width"]), int(row["height"])), "Wrong native size")
    if row["registered"]:
        source = row["registered"]
        check(re.fullmatch("[0-9a-f]{40}", source), "Invalid revision")
        folder = root / rel.parts[0]
        record = folder / ("proof-" + source[:8] + ".csv")
        check(record.resolve(strict=True) == record, "Indirect evidence register")
        with record.open(encoding="utf-8") as file:
            recorded = [item for item in csv.DictReader(file) if item["path"] == path.relative_to(folder).as_posix()]
        check(len(recorded) == 1 and recorded[0]["source"] == source and recorded[0]["sha256"] == row["sha256"],
              "Inconsistent evidence for " + rel.name)
    return data


def sheet(rows, template):
    check(rows and len(rows) % 2 == 0, "Incomplete pairing")
    check(len({row["sha256"] for row in rows}) == len(rows), "Repeated file")
    groups = list(dict.fromkeys(escape(row["section"]) for row in rows))
    groups_html = "".join(f'<button aria-pressed="false" data-group="{group}">{group}</button>' for group in groups)
    units = []
    for i in range(0, len(rows), 2):
        a, b = rows[i:i+2]
        n = f"{1+i//2:02d}"
        check(a["frame"] == n+"a" and b["frame"] == n+"b"
              and all(a[k] == b[k] for k in ("section", "title", "caption", "report")), "Bad pair " + n)
        title, section, caption = (escape(a[k]) for k in ("title", "section", "caption"))
        units.append(f'<article data-group="{section}" id="p{n}"><small>{n}　/　{section.upper()}</small>'
                     f'<h2>{title}</h2><p>{caption}</p><div class="pair">')
        for side in [a, b]:
            label = escape(side["label"])
            checked = escape(side["registered"][:8]) or "пробный кадр"
            path = "frames/" + side["frame"] + ".png"
            w, h = int(side["width"]), int(side["height"])
            units.append(f'<figure><a href="{path}"><img width="{w}" height="{h}" src="{path}" '
                         f'alt="{title} · {label}" loading="lazy"></a>'
                         f'<figcaption><b>{label}</b><small>{w} × {h}　/　{checked}</small></figcaption></figure>')
        units.append('</div></article>')
    return template.replace("{{ROWS}}", "".join(units)).replace("{{FILTERS}}", groups_html).replace(
        "{{COUNT}}", str(len(rows)//2))


def build(root, dest, index=INDEX, template=TEMPLATE):
    root = root.resolve(strict=True)
    with index.open(encoding="utf-8") as file:
        rows = list(csv.DictReader(file))
    page = sheet(rows, template.read_text(encoding="utf-8"))
    files = {"index.html": page.encode(), "index.csv": index.read_bytes()}
    for row in rows:
        files["frames/" + row["frame"] + ".png"] = read_png(root, row)
    dest.mkdir(exist_ok=False)
    (dest/"frames").mkdir()
    for name, data in files.items():
        (dest / name).write_bytes(data)
    packet = dest/"TERRACE-Phase9-Review.zip"
    with ZipFile(packet, "x", ZIP_STORED) as archive:
        for name, data in files.items():
            archive.writestr(name, data)
    with ZipFile(packet) as archive:
        check(archive.namelist() == list(files) and archive.testzip() is None, "Archive mismatch")
        for name, data in files.items():
            check(archive.read(name) == data == (dest/name).read_bytes(), "Unexpected bytes")
    digest = hashlib.sha256(packet.read_bytes()).hexdigest()
    (dest/(packet.name+".sha256")).write_text(digest+"  "+packet.name+"\n", encoding="utf-8")
    print(len(rows), "frames", packet.stat().st_size, "bytes", digest)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("fresh", type=Path)
    args = parser.parse_args()
    build(args.root, args.fresh)
