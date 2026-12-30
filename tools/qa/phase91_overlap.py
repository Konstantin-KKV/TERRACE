"""Measure projected quad overlap for the ordinary crowd. This is not a GPU fragment counter."""
import argparse
from collections import Counter, defaultdict
import csv
from math import ceil
from pathlib import Path
import re

from phase9_cutouts import read

AUDIENCE = Path(__file__).resolve().parents[2] / "src/Terrace.Client/StandSectionProof.Audience.cs"


def metrics():
    text = AUDIENCE.read_text(encoding="utf-8")
    def numbers(key, size):
        values = re.search(r"\b" + key + r"\s*=\s*\{([^}]+)};", text)[1]
        values = [int(x) for x in values.split(",") if x.strip()]
        if len(values) != size or min(values) <= 0:
            raise ValueError(f"Unexpected {key} in spectator atlas")
        return values
    return numbers("Width", 12), numbers("Crown", 12), numbers("HeadHeight", 24)


def rect(figure, atlas):
    # Mirror flips the texture, not the footprint. Work in the same 1672 x 941
    # source coordinates as TerraceCrowdCheck, including the transparent margin.
    x, y, height, pose, dye, _ = figure
    widths, crown, heads = atlas
    if pose < 12:
        scale = height / crown[pose]
        w, h, base = widths[pose], 506, 499
    else:
        cell = pose - 12
        scale = height / heads[cell]
        w = 192 if dye >= 0 else {0: 201, 1: 180}.get(cell, 192)
        h, base = ((349, 347), (348, 344), (327, 324))[cell // 8]
    return (x - scale*w/2, y - scale*base, x + scale*w/2, y + scale*(h-base))


def layers(rectangles, width=1672, height=941):
    # Sweep integer sample centres. No screenshot pixels are read or modified.
    def edge(p, limit):
        return min(limit, max(0, ceil(p - 0.5)))
    events = defaultdict(list)
    for x0, y0, x1, y1 in rectangles:
        x0, x1 = edge(x0, width), edge(x1, width)
        y0, y1 = edge(y0, height), edge(y1, height)
        if x1 <= x0 or y1 <= y0:
            continue
        events[y0].append((x0, x1, 1))
        events[y1].append((x0, x1, -1))
    coverage, line = Counter(), Counter()
    prev = 0
    for y, changes in sorted(events.items()):
        x, depth = 0, 0
        for stop in sorted(line):
            if depth:
                coverage[depth] += (stop-x)*(y-prev)
            depth += line[stop]
            x = stop
        if depth:
            raise ValueError("Unbalanced coverage")
        for a, b, delta in changes:
            line[a] += delta
            line[b] -= delta
            if line[a] == 0:
                del line[a]
            if line[b] == 0:
                del line[b]
        prev = y
    if line:
        raise ValueError("Unclosed rectangle")
    return coverage


def summary(figures, atlas):
    counts = layers(rect(p, atlas) for p in figures)
    area = sum(counts.values())
    cost = sum(k*v for k, v in counts.items())
    return area, cost, area - counts[1], max(counts, default=0), round(cost/area, 5) if area else 0


def compare(first, second):
    atlas = metrics()
    old, new = read(first), read(second)
    if old.keys() != new.keys() or len(new) != 216:
        raise ValueError("Need the same 216 camera samples")
    for key in sorted(old):
        split, a = old[key]
        other, b = new[key]
        if split != other or [p[:3] for p in a] != [p[:3] for p in b]:
            raise ValueError("Sample points differ")
        yield [*key, len(a), *summary(a, atlas), *summary(b, atlas)]


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    for key in ("first", "second", "output"):
        cli.add_argument(key, type=Path)
    args = cli.parse_args()
    rows = list(compare(args.first, args.second))
    with args.output.open("x", encoding="utf-8", newline="") as out:
        w = csv.writer(out, lineterminator="\n")
        w.writerow(["plate", "seed", "people", "wide", "study", "figures"] +
                   [kind + "_" + key for kind in ("before", "after")
                    for key in ("covered", "submitted", "multiple", "depth", "ratio")])
        w.writerows(rows)
    for density in ("22", "100"):
        subset = [r for r in rows if r[4] == density]
        print(density, len(subset), sum(r[5] for r in subset))
        for start in (6, 11):
            a, b, c = [sum(r[i] for r in subset) for i in range(start, start+3)]
            print(a, b, "submitted/covered", round(b/a, 4), "multiple %", round(100*c/a, 2),
                  "maximum", max(r[start+3] for r in subset))
