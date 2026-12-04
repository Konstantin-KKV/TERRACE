"""Capture live campaign screens and verify equal starting conditions for the three HQ designs."""
import argparse
import json
import os
from pathlib import Path
import struct
import subprocess

ROOT = Path(__file__).resolve().parents[2]
POINTER = "matchday_pointer_route"


def run(engine, directory, size, language, route, flags, expected):
    directory.mkdir(parents=True, exist_ok=True)
    env = dict(os.environ, TERRACE_CAPTURE_DIR=str(directory), TERRACE_QA_DRAIN_MANAGED_SCENES="1")
    command = [engine, "--path", str(ROOT / "src/Terrace.Client"), "--rendering-method", "gl_compatibility",
               "--resolution", size, "--audio-driver", "Dummy", "--max-fps", "60", "--script",
               str(ROOT / "tools/qa" / (route + ".gd")), "--quit-after", "2200", "--", "--language=" + language,
               "--expect-window", "--window-size=" + size, *flags]
    result = subprocess.run(command, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, timeout=100)
    (directory / "route.log").write_text(result.stdout)
    if result.returncode or expected not in result.stdout or any(line.startswith(("ERROR:", "SCRIPT ERROR:")) for line in result.stdout.splitlines()):
        raise RuntimeError(f"{directory}\n{result.stdout}")
    images = sorted(directory.glob("*.png"))
    if not images:
        raise RuntimeError(f"No images in {directory}")
    for path in images:
        with path.open("rb") as stream:
            dimensions = struct.unpack(">II", stream.read(24)[16:])
        if dimensions != tuple(map(int, size.split("x"))):
            raise RuntimeError(f"{path}: {dimensions}")
    print(f"{size} {language} {directory.name}: {len(images)} PNG", flush=True)
    return result.stdout


def review(engine, destination):
    baseline = None
    for size in ("1280x720", "1920x1080", "2560x1440"):
        for language in ("ru", "en"):
            root = destination / size / language
            for room in ("environment", "editorial", "people", "space"):
                flags = ["--design-review", "--hq-room=" + room]
                if room not in ("environment", "editorial"):
                    flags.append("--room-only")
                output = run(engine, root / room, size, language, POINTER, flags, "GODOT DESIGN REVIEW PASS")
                state = json.loads(next(line.removeprefix("DESIGN COMPARISON ") for line in output.splitlines()
                                        if line.startswith("DESIGN COMPARISON ")))
                if baseline is not None and state != baseline:
                    raise RuntimeError(f"{room} started with a different campaign: {state}")
                baseline = state
            if size != "1920x1080":
                continue
            for name, route, flags, marker in [
                ("assembly", POINTER, ["--assembly"], "ASSEMBLY POINTER PASS"),
                ("print", POINTER, ["--fanzine-check"], "FANZINE PASS"),
                ("career", POINTER, ["--career-check"], "CAREER BIOGRAPHY PASS"),
                ("archive", POINTER, ["--archive-check"], "ARCHIVE PAGE PASS"),
                ("premises", POINTER, ["--headquarters-check"], "HEADQUARTERS PASS"),
                ("missed-trip", POINTER, ["--low-budget"], "LOW BUDGET PASS"),
                ("save-register", "save_slots_route", [], "SLOTS PASS"),
                ("week-paper", POINTER, ["--week-paper"], "WEEK AND PAPER PASS"),
                ("settings", POINTER, ["--settings-check"], "SETTINGS PASS"),
                ("museum", "workshop_museum_route", [], "WORKSHOP PASS"),
                ("exchange", "international_exchange_route", ["--cancel-trip"], "CANCELLATION PASS"),
                ("evidence", "relationship_iceberg_route", [], "ICEBERG PASS"),
                ("atlas", "world_atlas_route", [], "ATLAS PASS"),
            ]:
                run(engine, root / name, size, language, route, flags, marker)
    print("All variants matched:", baseline)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--godot", default=os.environ.get("GODOT_BIN", "godot"))
    args = parser.parse_args()
    review(args.godot, args.destination.resolve())
