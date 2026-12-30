"""Audit Phase 9.1 native control samples, including all measured states of the two themes."""
import argparse
import csv
from itertools import product
import json
from pathlib import Path
import re

from phase9_lab import SIZES, verify


def audit(root):
    keys = None
    for language, size, percent in product(("ru", "en"), SIZES, (100, 125)):
        row = verify(root, language, size, percent, True)
        profile = root / f"{language}-{size[0]}x{size[1]}-{percent}"
        samples = json.loads((profile / "bounds.json").read_text())["contrast"]
        count, ratio = re.findall(r"^SAMPLED (\d+) min=([\d.]+)", (profile / "run.log").read_text(), re.M)[0]
        if keys is None:
            keys = set(samples)
        body = {k: v for k, v in samples.items() if k not in ("press", "leave")}
        if (len(body) != int(count) or len(body) < 88 or keys != set(samples)
                or abs(float(ratio) - min(body.values())) > 0.00001
                or not all(4.5 <= score <= 21 for score in samples.values())):
            raise ValueError(f"{profile}: contrast or coverage changed")
        yield row + [len(body), round(min(body.values()), 4), min(body, key=body.get)]


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("root", type=Path)
    cli.add_argument("destination", type=Path)
    args = cli.parse_args()
    rows = list(audit(args.root))
    with args.destination.open("x", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(("locale width height percent stage areas scroll_papers pointer keys proof_ratio "
                         "leave_ratio png geometry_sha256 image_sequence_sha256 sampled min_ratio min_pair").split())
        writer.writerows(rows)
    print(len(rows), "profiles,", sum(r[5] for r in rows), "areas,", sum(r[11] for r in rows),
          "screenshots,", sum(r[-3] for r in rows), "ink pairs, minimum", min(r[-2] for r in rows))
