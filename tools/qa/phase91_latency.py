"""Time visible actions in six fresh profiles or verify a previous native series."""
import argparse
import csv
from hashlib import sha256
import os
from pathlib import Path
import re
from statistics import median
import subprocess

ROOT = Path(__file__).resolve().parents[2]
ROUTES = {"load": ("phase9_opening_cost", "OPENING", "new save0 load0 save1 load1 save2 load2"),
          "tab": ("phase91_workbench_cost", "BENCH", "new workshop0 hq0 workshop1 hq1 workshop2 hq2 save")}


def run(folder):
    local = ROOT / "Local-TERRACE"
    engine = os.environ["GODOT_BIN"]
    if local.is_symlink() or local not in folder.resolve().parents:
        raise ValueError("Use a new private folder inside Local-TERRACE")
    if not Path(os.environ["TERRACE_DEV_LIBRARY"]).is_dir():
        raise ValueError("Missing internal art library")
    rev = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    subprocess.run(["git", "diff", "--quiet", rev, "--", "src"], cwd=ROOT, check=True)
    folder.mkdir()
    (folder / "revision").write_text(rev + "\n")
    for n in range(1, 4):
        for stem, (script, _, _) in ROUTES.items():
            dest = folder / f"{stem}{n}"
            dest.mkdir()
            env = dict(os.environ, TERRACE_CAPTURE_DIR=str(dest.resolve()), TERRACE_TRACE_BENCH="1",
                       TERRACE_QA_DRAIN_MANAGED_SCENES="1")
            with (dest / "run.log").open("xb") as log:
                subprocess.run([engine, "--path", "src/Terrace.Client", "--windowed", "--resolution", "1280x720",
                                "--rendering-method", "gl_compatibility", "--audio-driver", "Dummy",
                                "--quit-after", "14000", "--script", str(ROOT / "tools/qa" / (script + ".gd")),
                                "--", "--language=ru", "--window-size=1280x720"],
                               cwd=ROOT, env=env, stdout=log, stderr=subprocess.STDOUT, check=True)
    subprocess.run(["git", "diff", "--quiet", rev, "--", "src"], cwd=ROOT, check=True)


def parse(text, kind):
    _, tag, seq = ROUTES[kind]
    if ("ERROR:" in text or "Unhandled exception" in text or "WARNING:" in text
            or "TERRACE local art catalog ready:" not in text or "save=absent" not in text):
        raise ValueError("Review native warnings, assets or starting slot")
    proof = re.findall(r"^GODOT " + tag + r" COST PASS \(1280, 720\) ([0-9a-f]{64})$", text, re.M)
    samples = re.findall(r"^LATENCY (\w+) (\d+) (\d+)$", text, re.M)
    if len(proof) != 1 or [s[0] for s in samples] != seq.split() or len(samples) != text.count("LATENCY "):
        raise ValueError("Missing or repeated timing")
    if any(not 0 < int(offset) <= int(total) for _, total, offset in samples):
        raise ValueError("Invalid input time")
    return proof[0], [(key, int(total), int(offset)) for key, total, offset in samples]


def read(folders):
    rows = []
    for stem in ROUTES:
        for i in range(1, 4):
            files = [d / f"{stem}{i}" / "run.log" for d in folders]
            hits = [f for f in files if f.is_file()]
            if len(hits) != 1:
                raise ValueError(f"Expected one log for {stem}{i}")
            raw = hits[0].read_bytes()
            proof, samples = parse(raw.decode(), stem)
            rows.extend((stem, i, *s, proof, sha256(raw).hexdigest()) for s in samples)
    if len({r[-2] for r in rows}) != 1:
        raise ValueError("Control save mismatch across workshop and manual save routes")
    return rows


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("folders", type=Path, nargs="+")
    cli.add_argument("--run", action="store_true", help="Launch six isolated Godot windows into one new folder")
    cli.add_argument("--csv", type=Path)
    args = cli.parse_args()
    if args.run:
        if len(args.folders) != 1:
            cli.error("--run takes one destination")
        run(args.folders[0])
    rows = read(args.folders)
    if args.csv:
        with args.csv.open("x", encoding="utf-8", newline="") as out:
            writer = csv.writer(out, lineterminator="\n")
            writer.writerow("route process action key_to_frame_us activation_to_frame_us save_sha256 log_sha256".split())
            writer.writerows(rows)
    print("6 processes", len(rows), "key-to-display intervals in ms", rows[0][-2])
    for key in ("new", "save0", "save[12]", "load0", "load[12]", "workshop0", "workshop[12]", "hq0", "hq[12]", "save"):
        stems = ROUTES.keys() if key == "new" else [""]
        for stem in stems:
            values = [r[3]/1000 for r in rows if (not stem or stem == r[0]) and re.fullmatch(key, r[2])]
            print(key, stem, len(values), "min / median / max", min(values), median(values), max(values))


if __name__ == "__main__":
    main()
