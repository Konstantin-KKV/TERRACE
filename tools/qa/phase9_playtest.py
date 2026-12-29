"""Private role trials on a restored Mac kit, with no transfer or automated ratings."""
import argparse
import json
import os
import re
import shutil
import subprocess
from pathlib import Path

from phase9_fixtures import CASES, HERE, ROOT, collect
from phase9_macos import digest, inventory, require, verify, write_json

LAUNCH = "Phase9Review.command"
APP = "TERRACE.app"
DECK = "TERRACE Review"
GUIDES = ROOT / "docs/qa"


def kit_files(generated):
    files = {f"Scenarios/{name}": data for name, data in collect(generated).items()}
    files[LAUNCH] = (HERE / LAUNCH).read_bytes()
    for lang in ("RU", "EN"):
        files[f"START-{lang}.md"] = (GUIDES / f"PHASE_9_REVIEW_{lang}.md").read_bytes()
    return files


def extra(folder):
    contents = {}
    for path in folder.rglob("*"):
        name = path.relative_to(folder)
        if name.parts[0] == APP:
            continue
        require(not path.is_symlink(), "Unexpected link in kit")
        if path.is_dir():
            require(name.as_posix() == "Scenarios", "Extra folder")
        else:
            require(path.is_file() and path.stat().st_nlink == 1, "Unexpected file in kit")
            contents[name.as_posix()] = path.read_bytes()
    return contents


def launch(folder, output, case, language):
    stem = case + "-" + language
    log = output / (stem + ".log")
    env = {k: v for k, v in os.environ.items() if not k.startswith("TERRACE_")}
    env["TERRACE_VERIFY_PLAYTEST"] = "1"
    with log.open("xb") as stream:
        subprocess.run([str(folder / LAUNCH), language, case[-2:]], cwd=output, env=env, stdout=stream,
                       stderr=subprocess.STDOUT, check=True, timeout=180)
    trace = log.read_text()
    fresh = case == "p9-00"
    date, personal = ("2026-07-01", False) if fresh else (CASES[case][1], CASES[case][3])
    for token in ("EXPORTED INPUT enter start-" + ("new" if fresh else "continue"),
                  "EXPORTED INPUT pointer campaign-save-command", "EXPORTED INPUT pointer campaign-load-command",
                  "TERRACE start menu ready: slot=1 save=" + ("absent" if fresh else "present"),
                  "INTERNAL PLAYTEST PASS " + case + " " + date,
                  "EXPORTED SAVE PASS" if fresh else "EXPORTED RELOAD PASS"):
        require(trace.count(token) == 1, "Missing " + token)
    require(not any(s in trace for s in ("ERROR:", "Unhandled exception", "TERRACE local art catalog ready")),
            "Runtime error or external library")
    found = re.findall(r"^EXPORTED FRAME (.+)$", trace, re.M)
    edition = re.findall(f"^PRIVATE REOPEN {language} personal={personal} sha256=([0-9a-f]{{64}})$", trace, re.M)
    require(len(found) == len(edition) == 1, "Expected one private frame and save")
    frame = Path(found[0])
    require(frame.is_absolute() and not frame.is_symlink() and not frame.parent.is_symlink() and
            re.fullmatch("terrace-review-[a-f0-9]{32}", frame.parent.name) and
            frame.name == ("created.png" if fresh else "reloaded.png"), "Invalid capture path")
    slot = frame.parent / "campaign-save.json"
    require(not slot.is_symlink() and digest(slot) == edition[0], "Private save changed")
    data = frame.read_bytes()
    require(data.startswith(b"\x89PNG\r\n\x1a\n") and len(data) > 40000, "Invalid native frame")
    with (output / (stem + ".png")).open("xb") as stream:
        stream.write(data)
    print("PRIVATE CASE", stem, date, personal, edition[0][:10], flush=True)
    return frame.parent, dict(day=date, personal=personal, edition=edition[0], frame=digest(frame),
                              warnings=trace.count("WARNING:"))


def exercise(folder, output):
    profiles, runs = set(), {}
    for case in ["p9-00", *CASES]:
        for language in ("ru", "en"):
            profile, result = launch(folder, output, case, language)
            require(profile not in profiles, "Unexpected profile reuse")
            profiles.add(profile)
            runs[case + "-" + language] = result
        require(runs[case + "-ru"]["edition"] == runs[case + "-en"]["edition"],
                "Language affected the saved campaign")
    return runs


def rejection_trials(evidence, output):
    """Check admission before a profile is selected. Use a separate throwaway app copy."""
    app = evidence / "Clean install" / APP
    manifest = json.loads((evidence / "app.json").read_text())
    require(inventory(app) == manifest, "Changed source app")
    verify(app)
    output.mkdir()
    folder = output / "Scenarios"
    folder.mkdir()
    subprocess.run(["ditto", app, output / APP], check=True)
    require(inventory(output / APP) == manifest, "Changed copy")
    probe = folder / "p9-01.json"
    with probe.open("xb") as stream:
        stream.write(b"{}")
    (folder / "p9-02.json").symlink_to(probe)
    for case in ("p9-01", "p9-02", "p9-03", "p9-13"):
        env = {k: v for k, v in os.environ.items() if not k.startswith("TERRACE_")}
        env.update(TERRACE_PLAYTEST_CASE=case, TERRACE_VERIFY_PLAYTEST="1", TERRACE_QA_WINDOW="1")
        log = output / (case + ".log")
        with log.open("xb") as stream:
            proc = subprocess.run([output / APP / "Contents/MacOS/TERRACE", "--windowed", "--resolution", "1280x720",
                "--audio-driver", "Dummy", "--max-fps", "75", "--quit-after", "400", "--rendering-method",
                "gl_compatibility", "--", "--without-local-kit"], cwd=output, env=env, stdout=stream,
                stderr=subprocess.STDOUT, timeout=90)
        expected = "Unknown playtest case." if case == "p9-13" else "Missing internal scenario."
        text = log.read_text()
        require(proc.returncode == 1 and "Internal scenario unavailable: " + expected in text and
                "TERRACE start menu ready" not in text and "INTERNAL PLAYTEST" not in text, "Unexpected " + case)
        print("REFUSED", case, flush=True)


def package(evidence, generated, output):
    record = json.loads((evidence / "verified.json").read_text())
    rev = record["revision"]
    require(re.fullmatch(r"[a-f0-9]{40}", rev) and rev == subprocess.check_output(
        ["git", "rev-parse", rev], cwd=ROOT, text=True).strip(), "Unknown export revision")
    app = evidence / "Clean install" / APP
    manifest = json.loads((evidence / "app.json").read_text())
    require(not app.parent.is_symlink() and inventory(app) == manifest, "Incorrect internal app")
    verify(app)
    expected = kit_files(generated)
    output.mkdir()
    folder = output / DECK
    folder.mkdir()
    (folder / "Scenarios").mkdir()
    for name, data in expected.items():
        with (folder / name).open("xb") as stream:
            stream.write(data)
    (folder / LAUNCH).chmod(0o755)
    subprocess.run(["ditto", app, folder / APP], check=True)
    require(extra(folder) == expected and inventory(folder / APP) == manifest, "Unexpected staged file")
    archive = output / ("TERRACE-Review-mac-" + rev[:8] + ".zip")
    subprocess.run(["ditto", "-c", "-k", "--norsrc", "--keepParent", folder, archive], check=True)
    unpack = output / "Restored kit"
    unpack.mkdir()
    subprocess.run(["ditto", "-x", "-k", archive, unpack], check=True)
    recovered = unpack / DECK
    require(extra(recovered) == expected and inventory(recovered / APP) == manifest and
            os.access(recovered / LAUNCH, os.X_OK), "Incorrect restore")
    verify(recovered / APP)
    runs = exercise(recovered, output)
    require(extra(recovered) == expected and inventory(recovered / APP) == manifest, "Originals changed")
    write_json(output / "review.json", {"revision": rev, "archive": archive.name, "sha256": digest(archive),
               "bytes": archive.stat().st_size, "host": os.uname().machine, "distribution": False,
               "independent_sessions": 0, "runs": runs})
    print("PRIVATE REVIEW PASS", rev[:8], len(runs), archive.stat().st_size, digest(archive))


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    for key in ("evidence", "generated", "output"):
        cli.add_argument(key, type=Path)
    args = cli.parse_args()
    package(args.evidence.resolve(), args.generated.resolve(), args.output.resolve())
