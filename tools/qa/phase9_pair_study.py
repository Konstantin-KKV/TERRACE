"""Check paired native replays, lifetime samples and exact saved-game parity."""
import argparse
import csv
import hashlib
import itertools
import json
from pathlib import Path
import statistics
import struct

from phase9_played import comparable

from phase71_verify_profiles import percentiles
from phase9_stand import SIZES, check, intervals


def inspect(sample, label):
    runs = sample["timings"]
    check([(t["light"], t["warm"]) for t in runs] == [(0, True), (0, False), (4, False)], "missing warmup or lighting")
    check(all(t["public"] == runs[0]["public"] for t in runs), "spectator population changed")
    if label == "fallback":
        check(runs[0]["public"] == [0, 0], "expected fallback")
    else:
        check(min(runs[0]["public"]) > 0, "missing public illustration")
    cycles = sample["cycles"]
    check(len(cycles) >= 6, "short open loop")
    for field in ("nodes", "orphans", "resources", "frame_connections", "resize_connections"):
        check(len({c[field] for c in cycles}) == 1, f"unstable {field}")
    check(cycles[0]["orphans"] == 0, "orphan nodes")
    opens = [c["open_us"]/1000 for c in cycles]
    resizes = sample["resizes"]
    check([r["requested"] for r in resizes[:3]] == ["(1280, 720)", "(2560, 1440)", "(1366, 768)"]
          and len(resizes) == 4 and all(r["us"] > 0 for r in resizes), "resize sequence")
    check(resizes[-1]["requested"] == sample["resolution"], "wrong final window size")
    check(len(sample["played"]) == 64, "missing played save")
    for t in runs:
        ticks = t["ticks"]
        series = intervals([(b - a)/1000 for a,b in zip(ticks, ticks[1:])])
        check(3.2 <= series["seconds"] <= 4.5, "incomplete replay")
        if t["warm"]:
            continue
        deltas = [(b-a)/1000 for a,b in zip(ticks, ticks[1:])]
        _, p95, p99, worst = percentiles(deltas)
        data = dict(case=label, size=sample["resolution"], zoom=sample["scale"], quality=sample["preset"],
                    light=t["light"], holders=2, public_left=t["public"][0], public_right=t["public"][1],
                    frames=len(deltas), median_ms=statistics.median(deltas), p95_ms=p95, p99_ms=p99,
                    worst_ms=worst, misses=sum(d > 1000/60 for d in deltas), **series,
                    opens=len(opens), median_open_ms=statistics.median(opens), max_open_ms=max(opens),
                    max_resize_ms=max(r["us"] for r in resizes)/1000, played_sha256=sample["played"])
        for field in ("static", "textures", "buffers"):
            values = [int(c[field]) for c in cycles]
            data[field+"_min"] = min(values)
            data[field+"_max"] = max(values)
        yield data


def collect(folders, full=False):
    result = []
    cells = set()
    for folder in folders:
        log = (folder/"run.log").read_text()
        check("GODOT TWO SECTORS PASS" in log and "ERROR:" not in log and "Unhandled exception" not in log, "incomplete route")
        raw = (folder/"paired.json").read_bytes()
        sample = json.loads(raw)
        # ViewportTexture.GetSize reports a scaled logical extent in this
        # configuration. Check rendered pixel dimensions in the actual PNG.
        for r in sample["resizes"]:
            size = r["requested"].strip("()").replace(", ", "x")
            with (folder / f"resize-{size}.png").open("rb") as image:
                header = image.read(24)
            check(header[:8] == b"\x89PNG\r\n\x1a\n" and
                  str(struct.unpack(">II", header[16:])) == r["requested"], "wrong rendered resolution")
        save = (folder/"played.json").read_bytes()
        check(hashlib.sha256(save).hexdigest() == sample["played"], "changed raw save")
        fingerprint = comparable(json.loads(save), ("One stand, two crews", "Одна трибуна, два состава"))
        cells.add((sample["resolution"], sample["preset"]))
        for row in inspect(sample, folder.name):
            row["campaign_sha256"] = fingerprint
            row["raw_sha256"] = hashlib.sha256(raw).hexdigest()
            result.append({k: round(v, 6) if isinstance(v, float) else v for k,v in row.items()})
    check(len({r["campaign_sha256"] for r in result}) == 1, "campaign differs across display settings")
    if full:
        check(cells == set(itertools.product(map(str, SIZES), range(3))), "missing quality or size")
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folders", type=Path, nargs="+")
    parser.add_argument("--full", action="store_true")
    parser.add_argument("--csv", type=Path, required=True)
    args = parser.parse_args()
    rows = collect(args.folders, args.full)
    with args.csv.open("x") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    print(len(rows), "paired traces", sum(r["frames"] for r in rows), "intervals", sum(r["misses"] for r in rows),
          "over 1000/60 ms", "worst p95", max(r["p95_ms"] for r in rows))
