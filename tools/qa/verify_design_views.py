"""Render 18 native views for each locale, resolution and art mode in isolated Godot campaigns."""
import argparse
import csv
import hashlib
import itertools
import os
from pathlib import Path
import re
import struct
import subprocess
from concurrent.futures import ThreadPoolExecutor

ROOT = Path(__file__).resolve().parents[2]
SIZES = ("1280x720", "1920x1080", "2560x1440")
UI = ("menu", "settings", "headquarters", "council", "roster", "iceberg", "map",
      "calendar", "cashbook", "museum", "fanzine", "travel", "career", "passport")
PRINT = {"workshop": "01-club-print", "paid": "02-approved",
         "stadium": "matchday-stand-stage-wide", "outcome": "03-match"}


def capture(args, mode, size, lang, route):
    folder = args.output / f"{mode}-{size}-{lang}" / route
    folder.mkdir(parents=True, exist_ok=False)
    if route == "ui":
        script, option, marker = "screen_catalogue", "--primary", "GODOT SCREEN CATALOGUE PASS"
    else:
        script, option, marker = "terrace_display_chain_route", "--club-print", "GODOT CLUB PRINT PASS"
    command = [args.godot, "--path", str(ROOT / "src/Terrace.Client"), "--windowed",
               "--resolution", size, "--rendering-method", "gl_compatibility",
               "--audio-driver", "Dummy", "--max-fps", "100", "--script",
               str(ROOT / "tools/qa" / (script + ".gd")), "--quit-after", "9000",
               "--", "--language=" + lang, option]
    if mode == "base":
        command.append("--without-local-kit")
    log = folder / "run.log"
    with log.open("wb") as stream:
        result = subprocess.run(command, cwd=ROOT, timeout=360,
                                env=dict(os.environ, TERRACE_QA_TRACE_ART="yes", TERRACE_CAPTURE_DIR=str(folder)),
                                stdout=stream, stderr=subprocess.STDOUT)
    output = log.read_text(encoding="utf-8", errors="replace")
    if (result.returncode or marker not in output or re.search(r"ERROR:|Unhandled exception|Missing interface key:", output)
            or ("TERRACE local art catalog ready" in output) != (mode == "kit")):
        raise RuntimeError(f"Check Godot log {log}")
    if route == "ui":
        screens = dict(zip(UI, sorted(folder.glob("*.png")), strict=True))
    else:
        screens = {key: folder / (stem + ".png") for key, stem in PRINT.items()}
    for key, png in screens.items():
        data = png.read_bytes()
        if data[:8] != b"\x89PNG\r\n\x1a\n" or "%dx%d" % struct.unpack(">II", data[16:24]) != size:
            raise RuntimeError(f"Invalid frame or resolution in {png}")
        yield mode, lang, size, key, png.relative_to(args.output), hashlib.sha256(data).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="New directory for the original PNGs, logs and CSV")
    parser.add_argument("--godot", default=os.environ.get("GODOT_BIN", "godot"))
    parser.add_argument("--jobs", type=int, default=1, choices=range(1, 5))
    args = parser.parse_args()
    args.output = args.output.resolve()
    args.output.mkdir(parents=True, exist_ok=False)
    cases = itertools.product(("kit", "base"), SIZES, ("ru", "en"), ("ui", "print"))
    with ThreadPoolExecutor(max_workers=args.jobs) as pool, (args.output / "frames.csv").open("w", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["mode", "language", "size", "screen", "file", "sha256"])
        total = 0
        for group in pool.map(lambda case: list(capture(args, *case)), cases):
            writer.writerows(group)
            total += len(group)
            print(f"{total} frames checked", flush=True)
    print(f"TERRACE VIEW MATRIX PASS {total}")


if __name__ == "__main__":
    main()
