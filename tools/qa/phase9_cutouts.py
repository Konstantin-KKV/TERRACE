"""Compare neighbouring source cutouts on the actual native spectator draws."""

import argparse
import csv
from collections import Counter, defaultdict
from math import hypot, isfinite
from pathlib import Path

from phase9_rows import audit


def repeats(figures):
    """Count unordered pairs by underlying body, even if recoloured or flipped."""
    by_body = defaultdict(list)
    result = Counter(draws=len(figures))
    for x, y, h, body, tint, mirror in figures:
        for xx, yy, hh, dye, flip in by_body[body]:
            distance = hypot(x - xx, y - yy) / ((h + hh) / 2)
            result["near"] += distance < 1.25
            result["within_two"] += distance < 2
            result["same_print"] += distance < 1.25 and tint == dye and mirror == flip
        by_body[body].append((x, y, h, tint, mirror))
    return result


def read(folder):
    plates = audit(folder / "ordinary.csv")
    if any(v["outside_upper"] or v["outside_lower"] for v in plates.values()):
        raise ValueError("Spectator in a gangway")
    result = {}
    with (folder / "ordinary.csv").open() as feet, (folder / "poses.csv").open() as prints:
        for row, poses in zip(csv.DictReader(feet), csv.DictReader(prints), strict=True):
            keys = ("plate", "seed", "people", "wide", "study", "total", "upper")
            if any(row[k] != poses[k] for k in keys):
                raise ValueError("Runs do not describe the same frame")
            key = tuple(row[k] for k in keys[:5])
            people = []
            for foot, mark in zip(row["feet"].split(), poses["poses"].split(), strict=True):
                x, y = map(float, foot.split(":"))
                h, body, tint, flip = mark.split(":")
                h, body, tint, flip = float(h), int(body), int(tint), int(flip)
                if (not isfinite(h) or h <= 0 or not 0 <= body < 36 or flip not in (0, 1)
                        or not (tint == body - 36 or 0 <= tint < 8)):
                    raise ValueError("Invalid scale or cutout")
                people.append((x, y, h, body, tint, flip))
            result[key] = (int(row["upper"]), people)
    for key, (_, people) in result.items():
        if key[-1] == "22":
            full = set(result[(*key[:-1], "100")][1])
            if not set(people) <= full:
                raise ValueError(f"{key} spectator changed with occupancy")
    return result


def summarise(before, after):
    if before.keys() != after.keys():
        raise ValueError("Mismatched sampling")
    totals = defaultdict(Counter)
    for key, (split, figures) in before.items():
        later, other = after[key]
        if split != later or [p[:3] for p in figures] != [p[:3] for p in other]:
            raise ValueError(f"{key} locations, heights or counts changed")
        if not figures:
            continue
        for part, region in [("lower", slice(split, None)), ("upper", slice(split))]:
            if not figures[region]:
                continue
            target = totals[(key[0], part, int(key[-1]))]
            for label, sample in [("before", figures), ("after", other)]:
                for field, value in repeats(sample[region]).items():
                    target[f"{field}_{label}"] += value
    return totals


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("control", type=Path)
    parser.add_argument("trial", type=Path, nargs="?")
    parser.add_argument("--csv", type=Path)
    args = parser.parse_args()
    before = read(args.control)
    totals = summarise(before, read(args.trial) if args.trial else before)
    if args.csv:
        with args.csv.open("x", newline="") as out:
            fields = [f"{k}_{label}" for k in ("draws", "near", "same_print", "within_two")
                      for label in ("before", "after")]
            writer = csv.writer(out, lineterminator="\n")
            writer.writerow(["plate", "bank", "fill", *fields])
            for key, values in sorted(totals.items()):
                writer.writerow([*key, *(values[k] for k in fields)])
    for part in ("lower", "upper"):
        for fill in (22, 100):
            group = sum((v for (_, bank, n), v in totals.items() if (part, fill) == (bank, n)), Counter())
            print(part, fill, group["draws_before"], *(f"{k} {group[k+'_before']} -> {group[k+'_after']}"
                  for k in ("near", "same_print", "within_two")))


if __name__ == "__main__":
    main()
