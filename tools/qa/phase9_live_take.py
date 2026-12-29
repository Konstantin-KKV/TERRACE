"""Verify live paid-stand footage and emit a VFR playlist with source timings."""
import argparse
import csv
import hashlib
import re
from pathlib import Path
from statistics import median


def playlist(folder):
    with (folder / "frames.csv").open() as source:
        rows = list(csv.DictReader(source))
    if not rows or len(list((folder / "frames").glob("*.jpg"))) != len(rows):
        raise ValueError("unaccounted frames")
    origin = int(rows[0]["us"])
    intervals, events, signatures = [], [], set()
    parts = ["ffconcat version 1.0"]
    for index, row in enumerate(rows):
        if int(row["frame"]) != index or row["study"] != row["light"]:
            raise ValueError("frame number or lighting mismatch")
        if row["playing"] == "1":
            cue = (int(row["light"]), row["moment"])
            if cue[1] in ("OurGoals", "Whistle") and int(row["mood"]) != {"OurGoals": 8, "Whistle": 9}[cue[1]]:
                raise ValueError("missing crowd response")
            if not events or cue != events[-1]:
                events.append(cue)
        name = f"frames/{index:05}.jpg"
        signatures.add(hashlib.sha256((folder / name).read_bytes()).digest())
        parts.extend([f"file '{name}'", "option framerate 1000"])
        if index + 1 < len(rows):
            delta = int(rows[index+1]["us"]) - int(row["us"])
            if delta < 1000 or delta > 250000:
                raise ValueError(f"capture gap at {index}: {delta}us")
            intervals.append(delta)
            parts.append(f"duration {delta/1e6:.6f}")
    # Default campaign, home win with no visiting goal.
    sequence = "Arrival Entrance Display Play Interval Tension OurGoals Whistle Response".split()
    if events != [(light, moment) for light in (0, 4) for moment in sequence]:
        raise ValueError(f"unexpected playback order {events}")
    duration = int(rows[-1]["us"]) - origin
    if duration < 60000000 or len(signatures) < len(rows) / 2:
        raise ValueError("short or mostly static capture")
    print(f"{len(rows)} samples, {len(signatures)} distinct, {duration/1e6:.6f}s, "
          f"median {median(intervals)/1000:.3f}ms, max {max(intervals)/1000:.3f}ms")
    return "\n".join(parts) + "\n"


def verify_decode(folder):
    # Preserve the demuxer time base during decoding, including the null output.
    log = (folder / "vfr.log").read_text()
    if "non monotonic" in log or "error" in log.lower():
        raise ValueError("decode failure")
    # showinfo rounds pts_time beyond 100 seconds. Read exact stream ticks.
    clocks = re.findall(r"config in time_base:\s*(\d+)/(\d+)", log)
    if len(clocks) != 1 or min(map(int, clocks[0])) <= 0:
        raise ValueError("ambiguous decoder time base")
    scale, frequency = map(int, clocks[0])
    pts = [int(value) * scale * 1000000 / frequency for value in re.findall(r"\bpts:\s*(-?\d+)\b", log)]
    with (folder / "frames.csv").open() as source:
        ticks = [int(row["us"]) for row in csv.DictReader(source)]
    if not ticks or len(ticks) != len(pts) or any(b <= a for a, b in zip(pts, pts[1:])):
        raise ValueError("missing frames or non-increasing video timestamps")
    difference = max(abs(p - (u - ticks[0])) for p, u in zip(pts, ticks))
    if difference > 501:
        raise ValueError(f"source and video times differ by {difference}us")
    print(f"{len(ticks)} verified video timestamps, worst offset {difference:.1f}us")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--check-decode", action="store_true")
    args = parser.parse_args()
    folder = args.folder
    status = (folder / "run.log").read_text()
    if "LIVE TAKE PASS" not in status or "archive=true" not in status or "ERROR:" in status:
        parser.error("native playback or archived proof failed")
    plan = playlist(folder)
    if args.check_decode:
        verify_decode(folder)
    else:
        with (folder / "take.ffconcat").open("x") as target:
            target.write(plan)
