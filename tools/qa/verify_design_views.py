"""Render primary, inner or document native views for each locale, resolution and art mode in isolated Godot campaigns."""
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


INNER = ("voters", "prospects", "branches", "standings", "exchange", "club", "economy",
         "first-object", "object-source", "echo", "programme", "tariff", "budget", "cut",
         "hanging-plan", "open", "filed", "council", "ballot", "ownership", "depot")


PAGES = ("01-constitution", "02-leadership", "03-admissions", "04-branches", "05-iceberg",
         "06-dossier", "07-chronicle", "08-internal", "09-bench-0", "10-bench-1",
         "11-bench-2", "12-bench-3", "13-bench-4", "14-programme", "15-ranking",
         "16-receipts", "17-audit", "18-archive", "19-newspaper", "20-display",
         "21-register", "22-exhibitions", "23-week", "24-grounds", "25-day",
         "26-duties", "27-personal-money", "28-travel-book", "29-membership", "30-personal-log",
         "31-duty-printed", "32-proof", "32-proof-printed", "33-editions", "34-paid",
         "35-index", "36-vote")


JOURNEY = ("01-room", "02-first", "03-options", "04-chant", "04-home", "05-album", "06-away",
           "07-rail", "08-full-time", "09-return", "10-visits", "11-receipt", "12-book")


def capture(args, mode, size, lang, route, scale):
    suffix = "" if scale == 100 else f"-{scale}"
    folder = args.output / f"{mode}-{size}-{lang}{suffix}" / route
    folder.mkdir(parents=True, exist_ok=False)
    if route in ("inner", "pages"):
        script, option, marker = "document_reading_route", "--" + route, "GODOT DOCUMENT READING PASS " + lang.upper()
    elif route == "journey":
        script, option, marker = "matchday_pointer_route", "--match-journey", "GODOT MATCH JOURNEY PASS"
    elif route == "ui":
        script, option, marker = "screen_catalogue", "--primary", "GODOT SCREEN CATALOGUE PASS"
    else:
        script, option, marker = "terrace_display_chain_route", "--club-print", "GODOT CLUB PRINT PASS"
    command = [args.godot, "--path", str(ROOT / "src/Terrace.Client"), "--windowed",
               "--resolution", size, "--rendering-method", "gl_compatibility",
               "--audio-driver", "Dummy", "--max-fps", "100", "--script",
               str(ROOT / "tools/qa" / (script + ".gd")), "--quit-after", "9000",
               "--", "--language=" + lang, option]
    if route == "journey":
        # Capture with keyboard events so multiple native windows cannot steal each other's pointer.
        command.append("--keyboard")
    if args.jobs > 1 or route in ("inner", "pages", "journey"):
        command.append("--qa-draw")
    if scale == 125:
        command.append("--large-ui")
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
        raise RuntimeError(f"Check Godot log {log} (exit {result.returncode})")
    if route in ("inner", "pages", "journey"):
        stems = JOURNEY if route == "journey" else PAGES
        if route == "inner":
            stems = [f"{i:02}-{name}" for i, name in enumerate(INNER, 1)]
        screens = {stem[3:] if route == "inner" else stem: folder / f"{stem}.png" for stem in stems}
        if set(folder.glob("*.png")) != set(screens.values()):
            raise RuntimeError(f"Incomplete or unexpected captures in {folder}")
    elif route == "ui":
        screens = dict(zip(UI, sorted(folder.glob("*.png")), strict=True))
    else:
        screens = {key: folder / (stem + ".png") for key, stem in PRINT.items()}
    seen = set()
    for key, png in screens.items():
        data = png.read_bytes()
        if data[:8] != b"\x89PNG\r\n\x1a\n" or "%dx%d" % struct.unpack(">II", data[16:24]) != size:
            raise RuntimeError(f"Invalid frame or resolution in {png}")
        frame = mode, lang, size, key, png.relative_to(args.output), hashlib.sha256(data).hexdigest()
        if route in ("inner", "pages", "journey") and frame[-1] in seen:
            raise RuntimeError(f"Duplicated view in {png}")
        seen.add(frame[-1])
        yield (*frame, scale) if args.both_scales else frame


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="New directory for the original PNGs, logs and CSV")
    parser.add_argument("--godot", default=os.environ.get("GODOT_BIN", "godot"))
    parser.add_argument("--jobs", type=int, default=1, choices=range(1, 5))
    parser.add_argument("--extended", action="store_true", help="Five desktop sizes at 100 and 125 percent")
    parser.add_argument("--resolution", choices=(*SIZES, "1366x768", "1600x900"), help="Limit checks to a single size")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--journey", action="store_true", help="Follow home, away and season accounts at both UI scales")
    group.add_argument("--pages", action="store_true", help="Exercise document navigation and actions at both scales")
    group.add_argument("--inner", action="store_true", help="Exercise secondary pages at both UI scales")
    args = parser.parse_args()
    args.output = args.output.resolve()
    args.output.mkdir(parents=True, exist_ok=False)
    sizes = ("1280x720", "1366x768", "1600x900", *SIZES[1:]) if args.extended else SIZES
    if args.resolution:
        sizes = (args.resolution,)
    routes = ("pages",) if args.pages else ("inner",) if args.inner else ("ui", "print")
    if args.journey:
        routes = ("journey",)
    args.both_scales = args.extended or args.inner or args.pages or args.journey
    cases = itertools.product(("kit", "base"), sizes, ("ru", "en"), routes,
                              (125, 100) if args.both_scales else (100,))
    with ThreadPoolExecutor(max_workers=args.jobs) as pool, (args.output / "frames.csv").open("w", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["mode", "language", "size", "screen", "file", "sha256"] + (["scale"] if args.both_scales else []))
        total = 0
        for group in pool.map(lambda case: list(capture(args, *case)), cases):
            writer.writerows(group)
            total += len(group)
            print(f"{total} frames checked", flush=True)
    print(f"TERRACE VIEW MATRIX PASS {total}")


if __name__ == "__main__":
    main()
