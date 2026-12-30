"""Verify the live July career path and retain each original frame interval."""
import argparse
import csv
import hashlib
import re
from itertools import groupby
from pathlib import Path
from statistics import median

from phase9_live_take import verify_decode

CHAPTERS = "menu headquarters council workshop print match career day choice journey train album resume".split()
STAND = "Arrival Entrance Display Play Interval Tension OurGoals Whistle Response".split()


def playlist(folder):
    log = (folder / "run.log").read_text()
    # Accept both the original two fixtures and the longer calendar proof.
    # Require the exact new command count and dates, never just trailing frames.
    calendar = "CALENDAR PASS 2026-07-31 2026-08-01 48" in log.splitlines()
    expected = 48 if calendar else 42
    chapters = CHAPTERS + (["monthend", "august"] if calendar else [])
    with (folder / "frames.csv").open() as source:
        rows = list(csv.DictReader(source))
    if not rows or len(list((folder / "frames").glob("*.jpg"))) != len(rows):
        raise ValueError("unaccounted frames")
    if any(x in log for x in ("ERROR:", "Unhandled", "WARNING:")) or not all(
            x in log for x in ("save=absent", "resume=false", "RECEIPT 66.0 + 48", "RESULT 1.0 2026-07-10",
                               "DEPARTURE 0.0 2", f"NATIVE MONTH PASS {len(rows)} frames {expected} actions {rows[-1]['us']} us")):
        raise ValueError("missing outcome or unsuccessful live run")
    if [key for key, _ in groupby(r["chapter"] for r in rows)] != chapters:
        raise ValueError("missing chapter or repeated segment")
    if [key for key, _ in groupby(r["beat"] for r in rows if r["beat"])] != STAND:
        raise ValueError("missing or reordered stand movement")
    if re.findall(r"^TAKE (\w+) ", log, re.M) != chapters:
        raise ValueError("chapter log mismatch")
    intervals, previous, motion = [], 0, set()
    parts = ["ffconcat version 1.0"]
    for index, row in enumerate(rows):
        actions = int(row["inputs"])
        if int(row["frame"]) != index or actions < previous or actions > expected:
            raise ValueError("frame number or input counter mismatch")
        previous = actions
        name = f"frames/{index:05}.jpg"
        image = folder / name
        if not image.is_file() or image.stat().st_size == 0:
            raise ValueError(f"missing source {name}")
        if row["beat"]:
            if row["chapter"] != "match":
                raise ValueError("stand activity outside match")
            motion.add(hashlib.sha256(image.read_bytes()).digest())
        parts.extend([f"file '{name}'", "option framerate 1000"])
        if index + 1 < len(rows):
            gap = int(rows[index+1]["us"]) - int(row["us"])
            if gap < 39000:
                raise ValueError(f"invalid capture interval at {index}")
            intervals.append(gap)
            parts.append(f"duration {gap/1e6:.6f}")
    # Show the true duration of loading stalls. No trimming or interpolation.
    if previous != expected or int(rows[0]["inputs"]) != 0 or sum(intervals) < 120000000 or len(motion) < 100:
        raise ValueError("short, incomplete or static route")
    print(f"{len(rows)} frames, {len(motion)} distinct in playback, {sum(intervals)/1e6:.6f}s,"
          f" median {median(intervals)/1000:.3f}ms, max {max(intervals)/1000:.3f}ms")
    print("Gaps above 250ms", [(i, rows[i]["chapter"], gap) for i, gap in enumerate(intervals) if gap > 250000])
    return "\n".join(parts) + "\n"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--check-decode", action="store_true")
    args = parser.parse_args()
    plan = playlist(args.folder)
    if args.check_decode:
        if (args.folder / "take.ffconcat").read_text() != plan:
            parser.error("playlist changed after capture")
        verify_decode(args.folder)
    else:
        with (args.folder / "take.ffconcat").open("x") as target:
            target.write(plan)
