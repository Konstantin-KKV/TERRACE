"""Audit real replay sound traces against the recorded play clock."""
import argparse
import csv
import hashlib
import itertools
import json
import math
import statistics
from pathlib import Path

from phase73_audio_meter import meter


PARTS = ("first", "seek", "resume")
CASES = ("echo", "pulse", "cloth", "broken", "still", "silent")
LOCALES = ("ru", "en")


def require(ok, message):
    if not ok:
        raise ValueError(message)


def p95(values):
    return sorted(values)[math.ceil(.95 * len(values)) - 1]


def inspect(rows, silent):
    require(all(isinstance(row, list) and len(row) == 8 and
                all(isinstance(x, (float, int)) and math.isfinite(x) for x in row[1:]) for row in rows),
            "Malformed trace")
    require(tuple(k for k, _ in itertools.groupby(r[0] for r in rows)) == PARTS, "Incomplete or repeated section")
    result = []
    end = 0
    for part in PARTS:
        segment = [r for r in rows if r[0] == part]
        require(len(segment) >= (20 if part == "first" else 4), "Too few rendered samples")
        times = [r[2] for r in segment]
        require(times == sorted(times) and 0 <= times[0] <= times[-1] <= 3.201, "Invalid playhead")
        if part == "first":
            require(times[0] < .25 and times[-1] > 2.95, "Missed full play")
        elif part == "seek":
            require(abs(times[0] - 3.2*.48) < .1, "Seek failed")
        else:
            require(abs(times[0] - end) < .1, "Resume restarted play")
        end = times[-1]
        heard = [r for r in segment if r[3] >= 0]
        require(all(.8 <= r[4] <= 1.15 and r[3] >= -1 and r[5] >= -1 for r in segment), "Invalid stream values")
        row = dict(part=part, frames=len(segment), singing=len(heard),
                   start=round(times[0], 4), end=round(end, 4))
        if silent:
            require(not heard, "Unrecorded voice")
            result.append(dict(row, median_ms="", p95_ms="", worst_ms="", pair_ms=""))
            continue
        require(len(heard) >= .9 * len(segment), "Voice missing")
        offsets = [abs(r[3] - r[2] * r[4]) * 1000 for r in heard]
        pair = [abs(r[3] - r[5]) * 1000 for r in heard if r[5] >= 0]
        require(len(pair) >= .9 * len(heard), "Drums missing")
        # A local engineering limit of half a 360ms source beat. This is
        # sampled player position, with no claim about output latency.
        require(p95(offsets) < 180 and max(offsets) < 360, "Playhead drift")
        require(p95(pair) < 120, "Different drum and voice phase")
        result.append(dict(row, median_ms=round(statistics.median(offsets), 2),
                           p95_ms=round(p95(offsets), 2), worst_ms=round(max(offsets), 2),
                           pair_ms=round(p95(pair), 2)))
    return result


def launch(folder):
    case, lang = folder.name.rsplit("-", 1)
    require(case in CASES and lang in LOCALES, "Unknown launch")
    log = (folder/"run.log").read_text()
    require("ERROR:" not in log and "GODOT REVIEW CLOCK PASS" in log and
            "GODOT CHORUS PASS " + lang.upper() in log and "GODOT BALANCE PASS" in log,
            f"Missing successful replay in {folder.name}")
    expected = "Pulse" if case in ("silent", "pulse") else "Echo"
    require("GODOT REVIEW CLOCK PASS StandSound" + expected + " " in log, "Wrong recorded source")
    require(("still=true" in log) == (case == "still"), "Wrong accessibility condition")
    audio = folder/"review.wav"
    measure = meter(audio)
    require(measure["seconds"] > 4 and measure["hz"] > 0, "Missing mixed passage")
    trace = (folder/"timing.json").read_bytes()
    checked = inspect(json.loads(trace), case == "silent")
    return [dict(case=case, language=lang, **row, peak_dbfs=measure["peak_dbfs"],
                 timing_sha256=hashlib.sha256(trace).hexdigest(),
                 recording_sha256=hashlib.sha256(audio.read_bytes()).hexdigest()) for row in checked]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("launch", type=Path, nargs="+")
    parser.add_argument("--full", action="store_true")
    parser.add_argument("--csv", type=Path)
    args = parser.parse_args()
    names = [p.name for p in args.launch]
    require(len(names) == len(set(names)), "Duplicate capture")
    if args.full:
        require(set(names) == {x+"-"+y for x in CASES for y in LOCALES}, "Incomplete matrix")
    rows = [r for folder in sorted(args.launch) for r in launch(folder)]
    if args.csv:
        with args.csv.open("x", encoding="utf-8", newline="") as stream:
            out = csv.DictWriter(stream, fieldnames=list(rows[0]), lineterminator="\n")
            out.writeheader()
            out.writerows(rows)
    print(len(names), "runs", sum(r["frames"] for r in rows), "samples",
          max((r["p95_ms"] for r in rows if r["singing"]), default=None), "worst passage p95 ms")


if __name__ == "__main__":
    main()
