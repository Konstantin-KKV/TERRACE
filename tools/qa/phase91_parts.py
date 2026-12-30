"""Split the offline review into independent ZIPs. Keep each before and after pair together."""
import argparse
import csv
from io import StringIO
from pathlib import Path
from zipfile import ZipFile

from phase91_gallery import bundle


def partition(weights, low, high):
    # Every part must fit, including the last. Keep the original editorial sequence.
    lengths = [0]
    for weight in weights:
        if weight <= 0 or weight > high:
            raise ValueError("Invalid pair size")
        lengths.append(lengths[-1] + weight)
    cuts = {0: ()}
    for stop in range(1, len(lengths)):
        candidates = [cuts[start] + (stop,) for start in range(stop)
                      if start in cuts and low <= lengths[stop] - lengths[start] <= high]
        if candidates:
            cuts[stop] = min(candidates, key=lambda seq: (len(seq), max(
                lengths[b] - lengths[a] for a, b in zip((0,) + seq, seq))))
    if len(weights) not in cuts or not weights:
        raise ValueError("No complete partition at the requested size")
    return cuts[len(weights)]


def split(root, manifest, folder):
    with manifest.open(newline="", encoding="utf-8") as file:
        reader = csv.DictReader(file)
        rows = list(reader)
        header = reader.fieldnames
    sizes = [sum((root / r[s]).stat().st_size for s in ("before", "after") if r[s]) for r in rows]
    stops = partition(sizes, 30_000_000, 49_800_000)
    folder.mkdir(exist_ok=False)
    first, ordered = 0, []
    for i, stop in enumerate(stops, 1):
        part = folder / f"TERRACE-9-1-{i:02}-of-{len(stops):02}.csv"
        with part.open("x", encoding="utf-8", newline="") as file:
            table = csv.DictWriter(file, header, lineterminator="\n")
            table.writeheader()
            table.writerows(rows[first:stop])
        archive = part.with_suffix(".zip")
        bundle(root, part, archive)
        if not 30_000_000 <= archive.stat().st_size <= 50_000_000:
            raise ValueError(archive)
        with ZipFile(archive) as check:
            index = StringIO(check.read("index.csv").decode())
            ordered.extend(row["source"] for row in csv.DictReader(index))
        first = stop
    if ordered != [r[s] for r in rows for s in ("before", "after") if r[s]]:
        raise ValueError("Edited or omitted pair")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("root", "manifest", "folder"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    split(args.root, args.manifest, args.folder)
