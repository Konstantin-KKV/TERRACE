"""Audit real-time native stand traces. Pass one or more matching launch directories."""
import argparse
from collections import defaultdict
import json
from pathlib import Path

from phase71_verify_profiles import percentiles, verify

BUDGET = 1000 / 60


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def profile(folder, series, size=(1920, 1080), texture_size=(1920, 1080)):
    # First independently recompute the established per-run timings and counters.
    list(verify(folder))
    run = (folder / "run.log").read_text().splitlines()
    for r in (json.loads(s[12:]) for s in run if s.startswith("STAND BENCH ")):
        people = r["people"]
        key = f'{people:04d}-{r["label"]}.json'
        post = json.loads((folder / ("profile-" + key)).read_text())
        extra = json.loads((folder / ("trace-" + key)).read_text())
        frames = extra["frames"]
        check(extra["texture"] == str(tuple(map(float, texture_size))) and r["window"] == str(tuple(size))
              and r["limit"] == 0 and r["vsync"] == 1, f"unexpected display settings {folder}")
        check(extra["count"] == people and extra["holders"] == min(people, 7)
              and extra["poses"] == r["poses"] and extra["public"] == r["public"]
              and extra["cells"] > 0, f"projection mismatch {folder}/{key}")
        check(len(frames) == r["frames"] and sum(f[3] for f in frames) == r["stage_draws"],
              f"callback count differs from measured draws {folder}/{key}")
        # Control.draw fires just before the C# _Draw override. The older
        # callback therefore sees the previous sample. Cross-check every
        # overlapping pair, then use post-draw data for the current replay.
        commands = [frame[8] for frame in frames if frame[3]]
        for slot, metric in ((1, "crowd_ms"), (2, "materials_ms")):
            check(all(abs(ms - probe[slot] / 1000) < .00001
                      for ms, probe in zip(post[metric][1:], commands[:-1], strict=True)),
                  f"command probes out of step {folder}/{key} {metric}")
        dest = series[people]
        dest["stage_size"].append(r["stage"])
        dest["cards"].append(extra["cells"])
        dest["nodes"].append(r["nodes"])
        dest["main_render_shared"].append(extra["main_tid"] == extra["render_tid"])
        dest["calls"].extend(post["calls"])
        dest["cpu_ms"].extend(post["cpu_ms"])
        dest["gpu_ms"].extend(post["gpu_ms"])
        dest["frames"].extend(post["frame_ms"])
        dest["redraws"].append(r["stage_draws"])
        dest["init_ms"].append(r["init_ms"])
        previous = None
        for line, interval in zip(frames, post["frame_ms"], strict=True):
            tick, start, render, redraw, setup, primitives, texture, buffers, probe = line
            check(start <= render <= tick and len(probe) == 15 and probe[14] == extra["main_tid"],
                  f"unexpected frame trace {folder}/{key}")
            dest["main_ms"].append((render-start)/1000)
            dest["render_wall_ms"].append((tick-render)/1000)
            dest["setup_ms"].append(setup)
            dest["primitives"].append(primitives)
            dest["textures"].append(texture)
            dest["buffers"].append(buffers)
            if previous is not None:
                dest["texture_changes"].append(int(texture != previous[6]))
                dest["buffer_changes"].append(int(buffers != previous[7]))
                for label, slot in (("GC0", 4), ("GC1", 12), ("GC2", 5), ("GC_pause_us", 13)):
                    dest[label].append(probe[slot] - previous[8][slot])
            previous = line
            if interval > BUDGET:
                dest["miss_redraw"].append(redraw)
            if redraw:
                for label, slot in (("bank_us", 1), ("material_us", 2), ("allocated", 3), ("shadow_us", 6),
                                    ("atlas_us", 7), ("figures", 8), ("sort_us", 9),
                                    ("public_us", 10), ("bank_reuse", 11)):
                    dest[label].append(probe[slot])


def summary(src):
    frames = src["frames"]
    result = {"frames": len(frames), "fps": len(frames)*1000/sum(frames),
              "redraw_hz": sum(src["redraws"])*1000/sum(frames), "misses": len(src["miss_redraw"]),
              "misses_on_redraw": sum(src["miss_redraw"]), "frame_ms": percentiles(frames)}
    for key in ("stage_size", "nodes", "cards", "main_render_shared"):
        result[key] = sorted(set(src[key]))
    for key in ("GC0", "GC1", "GC2", "GC_pause_us", "texture_changes", "buffer_changes"):
        result[key] = sum(src[key])
    for key in ("calls", "cpu_ms", "gpu_ms", "init_ms", "main_ms", "render_wall_ms", "setup_ms",
                "primitives", "textures", "buffers", "bank_us", "material_us", "allocated", "shadow_us",
                "atlas_us", "figures", "sort_us", "public_us"):
        result[key] = percentiles(src[key])
    result["bank_cache_hits"] = sum(src["bank_reuse"])
    result["draws"] = sum(src["redraws"])
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folders", type=Path, nargs="+")
    parser.add_argument("--json", type=Path, help="optionally save pooled percentiles and counters")
    args = parser.parse_args()
    if not __debug__:
        parser.error("Use normal Python assertions for the inherited profile checks.")
    data = defaultdict(lambda: defaultdict(list))
    for directory in args.folders:
        profile(directory, data)
    results = {people: summary(samples) for people, samples in sorted(data.items())}
    print("people | FPS | redraw Hz | median | p95 | p99 | worst | misses | bank, shadow, material median us")
    for people, s in results.items():
        print(f'{people} | {s["fps"]:.2f} | {s["redraw_hz"]:.2f} | ' +
              ' | '.join(f'{t:.3f}' for t in s["frame_ms"]) +
              f' | {s["misses"]}/{s["frames"]} | {s["bank_us"][0]}, {s["shadow_us"][0]}, {s["material_us"][0]}')
    if args.json:
        args.json.write_text(json.dumps(results, indent=2) + "\n")
