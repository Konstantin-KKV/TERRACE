"""Audit one clean RU+EN native run of every specialised Phase 8 country start."""
import argparse
import csv
import json
from pathlib import Path
import re
import struct
import subprocess
import zlib

import phase8_native as native

ROUTES = {
    "rhine": "fleetroom", "danube": "tramproof", "firth": "bags", "lough": "leaves",
    "berezina": "indexstate", "neretva": "twovoices", "ibai": "ballcard", "drini": "fieldproof",
    "lana": "postproof", "mesaoria": "timekeeper", "turna": "songbook", "vatra": "kitloan",
    "filigrana": "twojars", "carmel": "passing", "varzea": "twoplaces", "zellij": "bookstrip",
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def verify_png(path):
    # Check every chunk. A screenshot can have a valid header and end with IEND
    # even if a copy lost data in the middle.
    with path.open("rb") as stream:
        require(stream.read(8) == b"\x89PNG\r\n\x1a\n", path)
        image = False
        while True:
            header = stream.read(8)
            require(len(header) == 8, path)
            size, kind = struct.unpack(">I4s", header)
            require(size <= 32 * 1024 * 1024, path)
            data = stream.read(size)
            require(len(data) == size and stream.read(4) == zlib.crc32(kind + data).to_bytes(4, "big"), path)
            if kind == b"IDAT" and size:
                image = True
            if kind == b"IEND":
                require(image and size == 0 and not stream.read(1), path)
                return


def index(rows):
    observed = {}
    for row in rows:
        key = row["case"], row["language"]
        require(key not in observed, f"duplicate row {key}")
        observed[key] = row
    expected = {(case, lang) for case in ROUTES.values() for lang in native.SIZES}
    require(set(observed) == expected, f"unexpected or missing rows {expected ^ set(observed)}")
    return observed


def inspect(root):
    source = root / "source.txt"
    revision = source.read_text().strip()
    require(re.fullmatch(r"[a-f0-9]{40}", revision), "expected a clean source revision")
    results = root / "results.csv"
    with results.open(newline="", encoding="utf-8") as file:
        observed = index(csv.DictReader(file))
    files = [source, results]
    summary = []
    for pack, case in ROUTES.items():
        flag = "--italy" if pack == "filigrana" else "--" + pack
        require(native.CASES[case][2][0] == flag and case in native.PROOFS, case)
        content = f"src/Terrace.Core/Content/{pack}-v1.json"
        book = json.loads(subprocess.check_output(["git", "show", f"{revision}:{content}"], cwd=native.ROOT))
        require(book["key"] == "terrace-" + pack, content)
        schedule = book["schedule"]
        for lang, size in native.SIZES.items():
            row = observed[case, lang]
            folder = root / f"{case}-{lang}"
            log = folder / "run.log"
            pictures = sorted(folder.glob("*.png"))
            require(not folder.is_symlink() and all(p.is_file() and not p.is_symlink() for p in [log, *pictures]), folder)
            require(row["window"] == "%dx%d" % size and int(row["images"]) == len(pictures), folder)
            require(native.digest(log) == row["log_sha256"] and row["result"] == "pass", log)
            text = log.read_text(encoding="utf-8")
            check = native.verdict(int(row["exit"]), text, case, lang, size, pictures)
            require(check == "pass", f"{case} {lang}: {check}")
            for picture in pictures:
                verify_png(picture)
            files.extend([log, *pictures])
            summary.append([pack, case, lang, schedule["topCount"], schedule["split"],
                            schedule["down"], schedule["up"], len(schedule["topDates"]), len(pictures),
                            next(line for line in text.splitlines() if line.startswith("GODOT ") and " PASS " in line)])
    return summary, files


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run", nargs="?", type=Path)
    args = parser.parse_args()
    if args.run is None:
        print("python3 -B tools/qa/phase8_native.py --only", *ROUTES.values())
        return
    root = args.run
    summary, files = inspect(root)
    manifest = root / "regions.sha256"
    report = root / "regions.csv"
    if manifest.exists() or report.exists():
        require(manifest.is_file() and report.is_file(), "incomplete previous report")
        with report.open(encoding="utf-8", newline="") as file:
            require(list(csv.reader(file))[1:] == [list(map(str, row)) for row in summary], report)
    else:
        with report.open("x", encoding="utf-8", newline="") as file:
            writer = csv.writer(file)
            writer.writerow(["pack", "route", "language", "teams", "split", "down", "up", "dates", "images", "result"])
            writer.writerows(summary)
    lines = [native.checksum_entry(root, path, native.digest(path)) for path in [*files, report]]
    if manifest.exists():
        require(manifest.read_text().splitlines() == lines, "evidence changed")
    else:
        with manifest.open("x", encoding="utf-8") as file:
            print(*lines, sep="\n", file=file)
    print(f"{len(ROUTES)} packs, {len(summary)} routes, {sum(row[8] for row in summary)} images, {len(lines)} checksums")


if __name__ == "__main__":
    main()
