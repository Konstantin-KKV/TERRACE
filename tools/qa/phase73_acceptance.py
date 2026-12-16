"""Reconcile 14 journey observations per locale and viewport with raw Godot runs."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct
from phase73_stand_matrix import verify_inputs, verify_runs, JOURNEYS, SIZES, require
from phase73_audio_meter import meter


def evidence(directory, markers, images, size, logfile="run.log"):
    raw = (directory / logfile).read_bytes()
    text = raw.decode()
    require(not any(term in text for term in ("ERROR:", "Unhandled exception", "Missing interface key")),
            f"Runtime error in {directory}")
    for marker in markers:
        require(marker in text, f"Missing {marker!r} in {directory}")
    frames = {}
    for name in images:
        png = (directory / (name + ".png")).read_bytes()
        require(png.startswith(b"\x89PNG\r\n\x1a\n") and struct.unpack(">II", png[16:24]) == size,
                f"Wrong dimensions {directory}/{name}")
        frames[name] = sha256(png).hexdigest()
    require(len(set(frames.values())) == len(images), f"Duplicate still in {directory}")
    return dict(source=directory.name, log=sha256(raw).hexdigest(), frames=frames)


def inspect(root):
    grounds = root / "grounds-final"
    cases = verify_inputs(grounds / "draw-1")
    other = root / "integrated"
    names = {f"{lang.lower()}-{w}x{h}": (lang, (w, h)) for lang, w, h in sorted(SIZES)}
    stadium = verify_runs(cases, [grounds / name for name in names])
    for name, (lang, size) in names.items():
        rows = {i: stadium[f"{lang}-{size[0]}x{size[1]}/{case}"] for i, case in enumerate(JOURNEYS, 2)}
        # One start covers several stages. Share the log but bind each check to its own frames.
        full = root / "matrix-final" / ("full-" + name)
        short = full.with_name("partial-" + name)
        common = [f"GODOT WAVE EIGHT DISPLAY PASS {lang}", "TERRACE DISPLAY CHAIN PASS"]
        for number, images in {
            1: ["01b-fixture", "01d-decision", "04-played-sector"],
            6: ["02-sector-workshop", "03a-quote", "03b-composition", "05-played-display"],
            7: ["05-review-day", "05-review-night"],
            9: ["05-review-goals", "05-review-whistle"],
            10: ["08-reloaded-display", "09-reloaded-order", "11-archive-night"],
        }.items():
            rows[number] = evidence(full, common + ["E03 17-24 report=", "EDITION ticket 88 revision 1.0",
                "full=true archive=false paid r1.0", "full=true archive=true paid r1.0", "need 2.0 · actual 2"],
                images, size)
        rows[8] = evidence(short, common + ["EDITION ticket 108 revision 1.0",
            "full=false archive=false paid r1.0", "full=false archive=true paid r1.0", "need 3.0 · actual 2"],
            ["05-played-display", "11-archive-night"], size)
        for number, kind in enumerate(("Journey", "Archive", "capacity"), 11):
            markers = [f"GODOT BALANCE PASS {lang}", str(size)]
            if kind == "capacity":
                markers.append("CAPACITY 16 -> 26 of 32")
                images = ["01-register", "02-booking", "03-shortfall"]
            else:
                markers += ["SAVED LESSON", "money=true repeated=false", "CONTRIBUTION " + kind,
                            "request true" if kind == "Archive" else "request false"]
                images = ["01-project", "02-reopened", "03-diary"]
            rows[number] = evidence(other / "native" / f"{kind}-{name}", markers, images, size, "runtime.log")
        audio = other / ("matrix-" + name)
        rows[14] = evidence(audio, [f"GODOT PHASE73 AUDIO PASS {lang} {size}", "unchanged outcomes"],
                            ["01-performance", "02-accessibility", "03-reduced"], size)
        rows[14]["mix"] = meter(audio / "native.wav")
        require(set(rows) == set(range(1, 15)), f"Incomplete {name}")
        yield name, dict(sorted(rows.items()))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("report", type=Path)
    args = parser.parse_args()
    checks = dict(inspect(args.root))
    with args.report.open("x") as stream:
        json.dump(checks, stream, indent=2)
        stream.write("\n")
    print(f"PASS {sum(map(len, checks.values()))} observations across {len(checks)} language/size combinations")
