"""Photograph 31 native UI states on four generated saves without editing the source slots."""
import argparse
import csv
import hashlib
import itertools
import json
import os
from pathlib import Path
import struct
import subprocess
from concurrent.futures import ThreadPoolExecutor

ROOT = Path(__file__).resolve().parents[2]
SIZES = ("1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440")
AGES = (0, 5, 20, 50)


def capture(args, case):
    size, age, lang, scale = case
    source = args.snapshots / f"year{age}.json"
    folder = args.output / f"{size}-{lang}-{scale}-y{age}"
    folder.mkdir()
    cmd = [args.godot, "--path", str(ROOT / "src/Terrace.Client"), "--windowed",
           "--resolution", size, "--rendering-method", "gl_compatibility", "--audio-driver", "Dummy",
           "--max-fps", "100", "--script", str(ROOT / "tools/qa/screen_catalogue.gd"), "--quit-after", "12000",
           "--", "--language=" + lang, "--qa-draw", "--season-review"]
    if scale == 125:
        cmd.append("--large-ui")
    log = folder / "run.log"
    env = dict(os.environ, TERRACE_QA_SEASON=str(source), TERRACE_CAPTURE_DIR=str(folder))
    with log.open("wb") as stream:
        result = subprocess.run(cmd, cwd=ROOT, timeout=600, env=env, stdout=stream, stderr=subprocess.STDOUT)
    report = log.read_text(errors="replace")
    required = ("SEASON DOCUMENTS READY", "GODOT SCREEN CATALOGUE PASS · 31")
    failures = ("ERROR:", "Unhandled exception", "Missing interface key:")
    if result.returncode or not all(mark in report for mark in required) or any(error in report for error in failures):
        raise RuntimeError(f"Check {log}")
    items = json.loads((folder / "screens.json").read_text())
    if len(items) != 31 or len({i['file'] for i in items}) != 31:
        raise RuntimeError(f"Incomplete review in {folder}")
    rows = []
    for item in items:
        path = folder / item["file"]
        data = path.read_bytes()
        if data[:8] != b"\x89PNG\r\n\x1a\n" or "%dx%d" % struct.unpack(">II", data[16:24]) != size:
            raise RuntimeError(f"Invalid frame {path}")
        rows.append((size, age, lang, scale, item["view"], path.relative_to(args.output), hashlib.sha256(data).hexdigest()))
    if len({row[-1] for row in rows}) != len(rows):
        raise RuntimeError(f"Duplicate frames in {folder}")
    print("PASS", folder.name, flush=True)
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("snapshots", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--godot", default=os.environ.get("GODOT_BIN", "godot"))
    parser.add_argument("--jobs", type=int, default=2, choices=range(1, 5))
    args = parser.parse_args()
    args.snapshots = args.snapshots.resolve()
    for age in AGES:
        if not (args.snapshots / f"year{age}.json").is_file():
            parser.error(f"Missing year{age}.json")
    args.output = args.output.resolve()
    args.output.mkdir(parents=True, exist_ok=False)
    cases = itertools.product(SIZES, AGES, ("ru", "en"), (100, 125))
    errors = []
    with ThreadPoolExecutor(max_workers=args.jobs) as pool, (args.output / "frames.csv").open("w", newline="") as out:
        writer = csv.writer(out)
        writer.writerow(["size", "years", "language", "scale", "screen", "file", "sha256"])
        jobs = [pool.submit(capture, args, case) for case in cases]
        for job in jobs:
            try:
                writer.writerows(job.result())
                out.flush()
            except (OSError, RuntimeError, subprocess.TimeoutExpired) as exc:
                errors.append(str(exc))
                print("FAIL", exc, flush=True)
    if errors:
        raise SystemExit(f"{len(errors)} season checks failed")
    print("TERRACE SEASON MATRIX PASS", len(jobs) * 31)


if __name__ == "__main__":
    main()
