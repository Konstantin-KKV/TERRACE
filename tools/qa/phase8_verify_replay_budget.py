"""Audit live and forced replay samples together with the Phase 7.2 counters."""
import argparse
import json
from collections import defaultdict
from pathlib import Path

from phase71_verify_profiles import percentiles
from phase72_verify_profiles import check, profile, summary


def collect(folders, tight):
    commands = defaultdict(lambda: defaultdict(list))
    mixes = defaultdict(list)
    for folder in folders:
        profile(folder, commands)
        for key in ("0002-first", "0002-repeat", "0200-first", "0600-first", "1008-first", "1008-repeat"):
            people = int(key[:4])
            raw = json.loads((folder / f"mix-{key}.json").read_text())
            check(len(raw) > 20, f"Insufficient live mix samples for {folder}/{key}")
            rates, effects, times, voices, pcm, counts, holders, cues, air, stamps = zip(*raw, strict=True)
            check(set(counts) == {people} and set(holders) == {min(7, people)} and set(cues) == {255},
                  f"Audience, paid holders or cues changed for {folder}/{key}")
            check(min(times) >= 0 and min(voices) > 0 and max(voices) <= 10 and min(pcm) > 0,
                  f"Invalid or silent audio trace for {folder}/{key}")
            check(set(rates) <= {60, 30, 20} and set(effects) <= {1, 2}, "Unexpected replay quality")
            if tight:
                check(set(rates) == {60, 30, 20} and set(effects) == {1, 2}, "Did not exercise both thresholds")
            # A capped stage can keep one drawing over several presented frames.
            # Count the two atmosphere passes once per drawing, never once per swap.
            unique = dict(zip(stamps, air, strict=True))
            check(len(unique) > 10 and max(air) > 0, "No atmosphere redraws")
            commands[people]["air_us"].extend(unique.values())
            mixes[people].extend(raw)
    result = {}
    for people, records in sorted(commands.items()):
        stats = summary(records)
        rates, effects, times, voices, pcm, *_ = zip(*mixes[people], strict=True)
        stats.update(atmosphere_us=percentiles(records["air_us"]), hz=sorted(set(rates)), detail=sorted(set(effects)), mix_control_us=percentiles(times),
                     max_sources=max(voices), pcm_bytes=max(pcm), samples=len(times))
        # Main-thread mix controls only. Native device latency is not measured by this test.
        print(people, stats["frames"], stats["misses"], round(stats["frame_ms"][1], 3),
              stats["hz"], stats["mix_control_us"][1], stats["pcm_bytes"], stats["allocated"][1])
        result[people] = stats
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("normal", type=Path, nargs="+")
    parser.add_argument("--tight", required=True, type=Path)
    parser.add_argument("--json", type=Path)
    args = parser.parse_args()
    if not __debug__:
        parser.error("Use normal Python assertions for the historical profile checks.")
    results = {"normal": collect(args.normal, False), "tight": collect([args.tight], True)}
    if args.json:
        args.json.write_text(json.dumps(results, indent=2) + "\n")
    for mode, series in results.items():
        for people, row in series.items():
            case = f"{mode}/{people}"
            check(row["atmosphere_us"][1] <= 1500, f"Atmosphere draw budget exceeded at {case}")
            check(row["mix_control_us"][1] <= 500, f"Main-thread audio budget exceeded at {case}")
            check(row["pcm_bytes"] <= 16 * 1024**2, f"Resident stand PCM budget exceeded at {case}")
            check(row["allocated"][1] <= 8192, f"Per-draw managed budget exceeded at {case}")
            check(row["textures"][-1] + row["buffers"][-1] <= 384 * 1024**2, f"Graphics budget exceeded at {case}")
            check(row["frame_ms"][1] <= 1000 / 60, f"Frame p95 exceeded at {case}")
            if mode == "normal":
                check(row["hz"] == [60] and row["detail"] == [2], f"Reference machine degraded at {case}")
    print("GODOT REPLAY BUDGET PASS")


if __name__ == "__main__":
    main()
