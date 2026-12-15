"""Recompute the live renderer summaries from frame arrays, including frame-budget misses."""
import argparse
import json
import math
from pathlib import Path


def percentiles(values):
    ordered = sorted(values)
    return [ordered[math.ceil(p * len(ordered)) - 1] for p in (0.50, 0.95, 0.99, 1)]


def verify(folder):
    lines = (folder / "run.log").read_text().splitlines()
    assert any("GODOT CLUB PRINT PASS" in line for line in lines)
    assert not any("ERROR:" in line or "Unhandled exception" in line for line in lines)
    rows = [json.loads(s[12:]) for s in lines if s.startswith("STAND BENCH ")]
    assert [(r["people"], r["label"]) for r in rows] == [
        (2, "first"), (2, "repeat"), (200, "first"), (600, "first"), (1008, "first"), (1008, "repeat")]
    for r in rows:
        path = folder / ("profile-%04d-%s.json" % (r["people"], r["label"]))
        series = json.loads(path.read_text())
        for key in ["frame_ms", "cpu_ms", "gpu_ms", "calls", "crowd_ms", "materials_ms"]:
            values = series[key]
            assert len(values) == r["stage_draws" if key in ("crowd_ms", "materials_ms") else "frames"]
            assert all(math.isclose(a, b, abs_tol=0.00001) for a, b in zip(percentiles(values), r[key], strict=True))
        frames = series["frame_ms"]
        assert math.isclose(1000 * len(frames) / sum(frames), r["avg_fps"], rel_tol=0.00001)
        assert sum(ms > 1000 / 60 for ms in frames) == r["over_budget"]
        if r["people"] == 1008:
            rate = 1000 * r["stage_draws"] / sum(frames)
            if "redraw_hz" in r:
                assert math.isclose(rate, r["redraw_hz"], rel_tol=0.00001)
            print(f'| {folder.name} {r["label"]} | {r["avg_fps"]:.1f} | {rate:.1f} | ' +
                  ' | '.join(f'{v:.2f}' for v in r['frame_ms']) +
                  f' | {r["over_budget"]}/{r["frames"]} | {r["calls"][-1]} | {r["cpu_ms"][1]:.2f} | ' +
                  f'{r["crowd_ms"][1]:.2f} | {r["materials_ms"][1]:.2f} | {r["init_ms"]:.2f} | ' +
                  f'{r["texture_bytes"]/1048576:.1f} |')
            yield from frames


if __name__ == "__main__":
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("folders", type=Path, nargs="+")
    intervals = [ms for f in args.parse_args().folders for ms in verify(f)]
    print("\nDense frames", len(intervals), "misses", sum(x > 1000 / 60 for x in intervals),
          "percentiles", percentiles(intervals), "aggregate fps", 1000 * len(intervals) / sum(intervals))
