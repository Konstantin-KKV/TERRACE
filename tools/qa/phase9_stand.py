"""Audit one or more live Phase 9 stand runs and optionally require the whole one-sector grid."""
import argparse
import contextlib
import csv
import hashlib
import io
import itertools
import json
import math
import re
import statistics
import struct
from collections import defaultdict
from pathlib import Path

from phase72_verify_profiles import check, profile, summary


SIZES = ((1280, 720), (1920, 1080), (2560, 1440))
PEOPLE = (2, 200, 600, 1008)
GRID = set(itertools.product(SIZES, range(3), (False, True), (True,)))
GRID.add(((1920, 1080), 2, True, False))


def intervals(samples):
    check(samples and all(math.isfinite(x) and x > 0 for x in samples), "Invalid frame interval")
    tail = sorted(samples, reverse=True)[:math.ceil(len(samples) * .01)]
    return dict(seconds=sum(samples)/1000, mean_ms=statistics.mean(samples),
                slowest_1pct_fps=1000/statistics.mean(tail),
                over_16_67=sum(t > 16.67 for t in samples))


def check_layers(setting, displays, bench):
    check(len(displays) == len(bench) == 6, "Missing projection")
    size, quality, night, cues = setting
    check((size, quality, night, cues) in GRID, "Unexpected configuration")
    expected = (255 if quality == 2 else 125) if cues else 0
    for d, r in zip(displays, bench, strict=True):
        check(d["people"] == r["people"] and d["attempt"] == r["label"]
              and d["night"] is night and d["quality"] == quality
              and d["mask"] == expected and d["holders"] == min(r["people"], 7),
              "Missing light, effects, people or replay identity")


def read_run(folder):
    lines = (folder/"run.log").read_text().splitlines()

    def records(key):
        return [json.loads(s[len(key):]) for s in lines if s.startswith(key)]

    (cfg,) = records("P9 STAND ")
    (entry,) = records("TERRACE STAND ENTRY ")
    size = (cfg["width"], cfg["height"])
    setting = size, cfg["quality"], cfg["night"], cfg["cues"]
    bench = records("STAND BENCH ")
    check_layers(setting, records("P9 DISPLAY "), bench)
    check(entry["window"] == str(size) and entry["max_fps"] == 0 and
          0 < entry["attach_to_draw_ms"] <= entry["navigation_to_draw_ms"], "Invalid first draw")
    check(any(re.fullmatch(r"GODOT CLUB PRINT PASS 340(?:\.0)? paid, holders 2/7(?:\.0)?", s)
              for s in lines), "Unexpected paid order")
    projection = [tuple(map(int, m.groups())) for s in lines
                  if (m := re.fullmatch(r"STAND FIRST PROJECTION (\d+) us=(\d+)", s))]
    check([n for n, _ in projection] == list(PEOPLE) and all(t>0 for _, t in projection),
          "Opening sequence missing")
    for picture in ("03-match", "dense-full", "replay"):
        with (folder/(picture+".png")).open("rb") as f:
            header = f.read(24)
        check(header.startswith(b"\x89PNG\r\n\x1a\n") and struct.unpack(">II", header[16:]) == size,
              "Capture size differs from reported size")
    # Recheck old raw series, callbacks, allocations, stage cells and frame timing.
    series = defaultdict(lambda: defaultdict(list))
    # Canvas-items stretch changes the ViewportTexture size reported by Godot.
    # Check that metadata separately from display size and PNG readback.
    canvas = tuple(math.ceil(n*n/base) for n,base in zip(size, (1920, 1080)))
    with contextlib.redirect_stdout(io.StringIO()):
        profile(folder, series, size, canvas)
    rows = []
    for people, us in projection:
        point = series[people]
        s = summary(point)
        check(all(r["gpu"] == entry["gpu"] for r in bench), "GPU changed")
        matching = [r for r in bench if r["people"] == people]
        check(len({(r["poses"],r["public"],r["stage"]) for r in matching}) == 1, "Projection drift")
        row = dict(size="%dx%d" % size, texture_report="%dx%d" % canvas, effects=cfg["quality"], night=int(cfg["night"]), cues=int(cfg["cues"]),
                   people=people, holders=min(people, 7), recorded_holders=2, public_marks=matching[0]["public"],
                   visible_poses=matching[0]["poses"], stage=matching[0]["stage"], frames=s["frames"],
                   **intervals(point["frames"]), fps=s["fps"], redraw_hz=s["redraw_hz"],
                   p50_ms=s["frame_ms"][0], p95_ms=s["frame_ms"][1], p99_ms=s["frame_ms"][2],
                   max_ms=s["frame_ms"][3], over_budget=s["misses"], bank_p95_us=s["bank_us"][1],
                   materials_p95_us=s["material_us"][1], gpu=entry["gpu"], first_ms=us/1000,
                   attached_ms=entry["attach_to_draw_ms"], navigation_ms=entry["navigation_to_draw_ms"],
                   peak_texture_bytes=max(point["textures"]), gc0=s["GC0"], gc1=s["GC1"], gc2=s["GC2"],
                   log_sha256=hashlib.sha256((folder/"run.log").read_bytes()).hexdigest())
        rows.append({k:round(v, 4) if isinstance(v,float) else v for k,v in row.items()})
    return setting, rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folders", nargs="+", type=Path)
    parser.add_argument("--full", action="store_true")
    parser.add_argument("--csv", type=Path)
    args = parser.parse_args()
    if not __debug__:
        parser.error("Use normal Python assertions for the inherited profile checks.")
    seen = set()
    rows = []
    for folder in args.folders:
        key, result = read_run(folder)
        check(key not in seen, "Duplicate run")
        seen.add(key)
        rows.extend(result)
    if args.full:
        check(seen == GRID, f"Incomplete matrix. Missing {GRID - seen}")
    rows.sort(key=lambda r: (r["size"],r["effects"],r["night"],r["cues"],r["people"]))
    if args.csv:
        with args.csv.open("x", newline="") as f:
            writer = csv.DictWriter(f, fieldnames=rows[0].keys(), lineterminator="\n")
            writer.writeheader()
            writer.writerows(rows)
    print(len(seen), "runs", sum(r["frames"] for r in rows), "frames",
          sum(r["p95_ms"] > 16.7 for r in rows), "over target out of", len(rows), "cases")


if __name__ == "__main__":
    main()
