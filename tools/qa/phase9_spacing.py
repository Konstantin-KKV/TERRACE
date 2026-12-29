"""Pair native campaign runs from phase9_spacing.gd and check resolved layout."""
import argparse
import csv
from hashlib import sha256
from itertools import product
import json
from pathlib import Path

from phase9_lab import BASIC, MORE, SIZES, verify

STEPS = (4, 8, 12, 16, 24, 32, 48)
TYPES = {"HBoxContainer": "Row", "VBoxContainer": "Stack"}
SCENES = (BASIC + " " + MORE).split()


def measure(rows, migrated):
    if not rows:
        raise ValueError("Missing controls")
    named = manual = off = flush = 0
    for kind, variant, size, local in rows:
        if kind not in TYPES or type(size) is not int or type(local) is not bool:
            raise ValueError("Invalid box sample")
        if variant.startswith("Terrace") and not local:
            expected = "Terrace" + TYPES[kind] + str(size)
            if variant != expected or size not in (0, *STEPS):
                raise ValueError(f"{variant} resolved as {size} on {kind}")
            named += 1
        if migrated and not local and not variant and size != (8 if kind=="HBoxContainer" else 12):
            raise ValueError(f"Unresolved theme default {kind} {size}")
        manual += int(local)
        off += int(size != 0 and size not in STEPS)
        flush += int(size == 0)
    return len(rows), named, manual, off, flush


def audit(base, language, size, percent, migrated):
    proof = verify(base, language, size, percent, True)
    path = base / f"{language}-{size[0]}x{size[1]}-{percent}" / "spacing.json"
    data = path.read_bytes()
    samples = json.loads(data)
    if set(samples) != set(SCENES):
        raise ValueError(f"{path} missing state")
    series = [measure(samples[name], migrated) for name in SCENES]
    # The first two captures belong to the separate synthetic typesetting tab.
    if migrated and min(row[1] for row in series[2:])==0:
        raise ValueError(f"No live theme controls in {path}")
    totals = [sum(column) for column in zip(*series)]
    return [*proof[:4], "grid" if migrated else "control", *totals, proof[5], *proof[7:9],
            proof[11], *proof[12:], sha256(data).hexdigest()]


def compare(before, after):
    for language, size, percent in product(("ru","en"), SIZES, (100,125)):
        a, b = [audit(folder,language,size,percent,changed)
                for changed,folder in enumerate((before,after))]
        if b[6]<=a[6] or b[7]>=a[7] or b[8]>=a[8] or b[10:14]!=a[10:14] or b[15]==a[15]:
            raise ValueError(f"Check pairs {a[:4]}")
        yield a
        yield b


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("before", "after", "csv"):
        parser.add_argument(key, type=Path)
    args = parser.parse_args()
    rows = list(compare(args.before, args.after))
    with args.csv.open("x", newline="") as output:
        writer = csv.writer(output, lineterminator="\n")
        writer.writerow("language width height zoom profile boxes named overrides off_grid flush bounds pointer keyboard images bounds_sha256 images_sha256 spacing_sha256".split())
        writer.writerows(rows)
    print("Paired profiles", len(rows)//2)
    for start in range(2):
        print(rows[start][4], [sum(row[n] for row in rows[start::2]) for n in range(5,14)])
