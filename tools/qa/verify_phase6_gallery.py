"""Rendered integration checks for the Phase 6 gallery. Use a built debug client and the internal art library."""

import argparse
import concurrent.futures
import json
import os
from pathlib import Path
import struct
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
QA = ROOT / "tools" / "qa"
CLIENT = ROOT / "src" / "Terrace.Client"
LARGE = "--large-ui"
# Each route supplies a fresh isolated user directory. Never point a route at a player profile.
CASES = {
    "mixed": ("terrace_display_chain_route", "TERRACE DISPLAY CHAIN PASS", "--venues", "--material-studies"),
    "cloth": ("terrace_display_chain_route", "GODOT CLUB PRINT PASS", "--club-print", "--expanded-end",
              "--material-studies", "--studies", "--drill", "--linked", "--unfurl", LARGE),
    "workshop": ("workshop_transforms_route", "GODOT WORKSHOP TRANSFORM PASS", "--compare-revisions", LARGE),
    "roll": ("assembly_table_route", "GODOT REGISTER PASS", "--size-roll", LARGE),
    "contacts": ("career_contacts_route", "GODOT CAREER CONTACTS PASS", LARGE),
    "career": ("career_path_route", "GODOT CAREER PATH PASS"),
    "issue": ("career_path_route", "GODOT CAREER ISSUE PASS", "--issue"),
    "map": ("world_atlas_route", "GODOT ATLAS PASS", LARGE),
    "cash": ("cashbook_history_route", "GODOT CASHBOOK HISTORY PASS", LARGE),
    "fleet": ("travel_capacity_route", "GODOT TRAVEL CAPACITY PASS", LARGE),
    "museum": ("museum_gallery_route", "GODOT MUSEUM GALLERY PASS", LARGE),
    "history": ("museum_gallery_route", "GODOT MUSEUM HISTORY PASS", "--banner-history", LARGE),
}
SAMPLES = {
    "portraits": ("TERRACE_QA_SEASON", "screen_catalogue", "GODOT SCREEN CATALOGUE PASS",
                  "--season-review", "--portrait-register", "--all-register-photos", "--compact"),
    "passport": ("TERRACE_QA_SEASON", "screen_catalogue", "HISTORY PASSPORT TEST PASS",
                 "--season-review", "--visit-archive", "--compact"),
    "network": ("TERRACE_QA_DENSE_SLOT", "late_archive_iceberg_route", "GODOT OBSERVER NETWORK PASS 200",
                "--iceberg-sheets", "--known=200", LARGE),
}


def capture(args, output, task):
    name, lang = task
    route, marker, *flags = CASES.get(name) or SAMPLES[name][1:]
    folder = output / f"{name}-{lang}"
    folder.mkdir()
    command = [args.godot, "--path", str(CLIENT), "--windowed", "--resolution", args.size,
               "--rendering-method", "gl_compatibility", "--audio-driver", "Dummy", "--max-fps", "100",
               "--script", str(QA / (route + ".gd")), "--quit-after", "9000", "--", "--language=" + lang,
               "--qa-draw", *flags]
    log = folder / "runtime.log"
    env = dict(os.environ, TERRACE_CAPTURE_DIR=str(folder), TERRACE_QA_TRACE_ART="yes")
    with log.open("wb") as stream:
        try:
            code = subprocess.run(command, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT,
                                  timeout=420, check=False).returncode
        except subprocess.TimeoutExpired:
            code = -1
    text = log.read_text(encoding="utf-8", errors="replace")
    images = [f for f in folder.iterdir() if f.suffix.lower() in (".png", ".jpg")]
    ok = code == 0 and marker in text and bool(images)
    for reason in ("ERROR:", "Unhandled exception", "Missing interface key:"):
        ok = ok and reason not in text
    for image in images:
        if image.suffix == ".png":
            with image.open("rb") as stream:
                header = stream.read(24)
            ok = ok and len(header) == 24 and header[:8] == b"\x89PNG\r\n\x1a\n"
            ok = ok and "%dx%d" % struct.unpack(">II", header[16:]) == args.size
    print(folder.name, "PASS" if ok else "FAIL", len(images), flush=True)
    return dict(case=name, language=lang, ok=ok, images=len(images), exit_code=code, flags=flags)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", default=os.environ.get("GODOT_BIN", "godot"))
    parser.add_argument("--size", choices=("1280x720", "1920x1080", "2560x1440"), default="1280x720")
    parser.add_argument("--jobs", choices=(1, 2), type=int, default=1)
    parser.add_argument("--language", choices=("ru", "en", "both"), default="both")
    parser.add_argument("--only", nargs="+", choices=list(CASES) + list(SAMPLES))
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    cases = args.only or list(CASES) + [key for key, spec in SAMPLES.items() if os.environ.get(spec[0])]
    for name in cases:
        if name in SAMPLES:
            key = SAMPLES[name][0]
            slot = Path(os.environ.get(key, ""))
            if not slot.is_absolute() or not slot.is_file():
                parser.error(f"{key} must name an absolute isolated QA slot")
    languages = ["ru", "en"] if args.language == "both" else [args.language]
    tasks = [(name, lang) for name in dict.fromkeys(cases) for lang in languages]
    output = Path(tempfile.mkdtemp(prefix="terrace-gallery-", dir=args.output)).resolve()
    print("Gallery evidence in", output, flush=True)
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.jobs) as pool:
        results = list(pool.map(lambda task: capture(args, output, task), tasks))
    summary = dict(size=args.size, cases=results, omitted=[n for n in [*CASES, *SAMPLES] if n not in cases])
    (output / "results.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    return 0 if all(case["ok"] for case in results) else 1


if __name__ == "__main__":
    raise SystemExit(main())
