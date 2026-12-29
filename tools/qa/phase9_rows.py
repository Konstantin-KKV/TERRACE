"""Audit ordinary spectator and supporter positions against surveyed empty plates."""

import argparse
import csv
from collections import Counter
import itertools
from math import isfinite
from pathlib import Path

PLATES = ("compact-english", "modern-arena", "eastern-europe", "balkan-terrace",
          "italian-curved", "south-american")
UPPER = {"modern-arena", "italian-curved", "south-american"}


def bad_lower(key, x, y):
    """Generous outlines, excluding visible stripe interiors and balcony edges."""
    d = abs(x - 836)
    if key == "compact-english":
        return not 414 <= y <= 604 or abs(x - (405 - .37 * (y - 416))) < 28 or abs(x - (1280 + .38 * (y - 416))) < 28
    if key == "balkan-terrace":
        return not (414 <= y <= 698 and 307 - .30 * (y - 415) <= x <= 1244 + .37 * (y - 415))
    if key == "modern-arena":
        return not 476 <= y <= 636 or d < 14 or abs(d - (326 + .47 * (y - 480))) < 13 or abs(d - (572 + .83 * (y - 480))) < 13
    if key == "eastern-europe":
        return not 446 <= y <= 693 or abs(d - (265 + .316 * (y - 450))) < 14 or (y < 592 and 414 < d < 474)
    if key == "south-american":
        return not 469 <= y <= 656 or d < 11 or abs(d - (295 + .47 * (y - 470))) < 14 or abs(d - (479 + .88 * (y - 470))) < 12
    # The upper ends of the five yellow stairs are closer to the facade.
    d = abs(x - 842)
    return (not 483 <= y <= 660 or (y < 510 and d < 284) or d < 12 or
            abs(d - (260 - .34 * (y - 518))) < 12 or abs(d - (516 - .59 * (y - 506))) < 13)


def bad_upper(key, x, y):
    d = abs(x - 836)
    if key == "modern-arena":
        return (not 296 <= y <= 398 or d < 11 or
                (y >= 349 and (d < 30 or 237 < d < 298 or 536 < d < 605)) or
                abs(d - (236 + .46 * (y - 302))) < 10 or abs(d - (507 + .88 * (y - 302))) < 10)
    if key == "south-american":
        return (not 165 <= y <= 324 or d < 9 or
                (240 <= y <= 281 and (d < 31 or 234 < d < 294 or 451 < d < 513)) or
                abs(d - (239 + .29 * (y - 175))) < 8 or abs(d - (441 + .43 * (y - 172))) < 8)
    d = abs(x - 841)
    return (not 302 <= y <= 461 - .000088 * d * d or (y < 367 - .00012 * d * d) or d < 10 or
            (y >= 438 and d < 35) or (y >= 413 and 352 < d < 424) or
            (y >= 379 and 581 < d < 694) or
            abs(d - (207 - .27 * (y - 370))) < 9 or abs(d - (433 - .49 * (y - 350))) < 9)


def audit(path):
    counts = {key: Counter() for key in PLATES}
    populations = {}
    required = set(itertools.product(PLATES, (11, 72), (0, 3, 200), (0, 1), (100, 22, 0)))
    with Path(path).open(encoding="utf-8", newline="") as source:
        for row in csv.DictReader(source):
            plate = row["plate"]
            case = (plate, *(int(row[k]) for k in ("seed", "people", "wide", "study")))
            if case not in required:
                raise ValueError(f"Unknown or duplicate observation {case}")
            required.remove(case)
            points = row["feet"].split()
            upper = int(row["upper"])
            if (not 0 <= upper <= len(points) or len(points) != int(row["total"])
                    or bool(points) != bool(case[-1])
                    or bool(upper) != bool(plate in UPPER and case[-2] and case[-1])):
                raise ValueError(f"Missing, surplus or misplaced crowd sample {case}")
            if len(set(points)) != len(points):
                raise ValueError(f"Duplicate spectator origin {case}")
            populations.setdefault(case[:-1], {})[case[-1]] = set(points)
            for i, point in enumerate(points):
                x, y = map(float, point.split(":"))
                if not isfinite(x) or not isfinite(y) or not (0 <= x < 1672 and 0 <= y < 941):
                    raise ValueError(f"Off plate {case} {x} {y}")
                band = "upper" if i < upper else "lower"
                counts[plate][band] += 1
                if (bad_upper if i < upper else bad_lower)(plate, x, y):
                    counts[plate]["outside_" + band] += 1
    if required:
        raise ValueError(f"Missing {len(required)} cases")
    for condition, by_density in populations.items():
        if not by_density[22] < by_density[100]:
            raise ValueError(f"Thinning the crowd moved or retained every spectator {condition}")
    return counts


def audit_party(path):
    counts = {key: Counter() for key in PLATES}
    required = set(itertools.product(PLATES, (11, 72), (17, 96, 97, 200, 600, 1008)))
    with Path(path).open(encoding="utf-8", newline="") as source:
        for row in csv.DictReader(source):
            plate = row["plate"]
            n = int(row["people"])
            case = plate, int(row["seed"]), n
            if case not in required:
                raise ValueError(f"Unknown or duplicate party {case}")
            required.remove(case)
            points = row["feet"].split()
            if len(set(points)) != n or len(points) != n:
                raise ValueError(f"Missing or shared ticket position {case}")
            # Guard against stacking origins so closely that a nominally
            # distinct second person disappears behind the first one.
            grid = {}
            for point in points:
                x, y = map(float, point.split(":"))
                if not isfinite(x) or not isfinite(y) or not (0 <= x < 1672 and 0 <= y < 941):
                    raise ValueError(f"Off plate {case} {x} {y}")
                ix, iy = int(x / 3), int(y / 3)
                for a in range(ix - 1, ix + 2):
                    for b in range(iy - 1, iy + 2):
                        for u, v in grid.get((a, b), ()):
                            if (u-x)**2 + (v-y)**2 < 9:
                                counts[plate]["overlap"] += 1
                grid.setdefault((ix, iy), []).append((x, y))
                counts[plate]["tickets"] += 1
                if bad_lower(plate, x, y):
                    counts[plate]["outside"] += 1
    if required:
        raise ValueError(f"Missing {len(required)} parties")
    return counts


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("register", type=Path)
    parser.add_argument("--party", action="store_true", help="Inspect tickets ahead of camera clipping")
    args = parser.parse_args()
    if args.party:
        bad = 0
        for key, n in audit_party(args.register).items():
            bad += n["outside"] + n["overlap"]
            print(key, n["outside"], "/", n["tickets"], "overlaps", n["overlap"])
        if bad:
            raise SystemExit(f"{bad} invalid positions or pairs")
        return
    counts = audit(args.register)
    bad = 0
    for plate, c in counts.items():
        bad += c["outside_upper"] + c["outside_lower"]
        print(plate, c["outside_lower"], "/", c["lower"], c["outside_upper"], "/", c["upper"])
    if bad:
        raise SystemExit(f"{bad} spectator origins in excluded areas")


if __name__ == "__main__":
    main()
