"""Read-only cross-check of the Phase 7 campaign evidence and standalone route logs."""
import argparse
import csv
import hashlib
import json
import re
from pathlib import Path

from check_career_continuity import verify_slots

POLICIES = "passive travel council handover defer crew household press recovery".split()
YEARS = (1, 5, 10, 25, 50)


def check(valid, error):
    if not valid:
        raise ValueError(error)


def careers(root):
    for seed in (2026, 99):
        base = root / f"seed{seed}"
        with (base / "comparison.csv").open(newline="", encoding="utf-8") as source:
            manifest = list(csv.DictReader(source))
        check(len(manifest) == len(YEARS) * len(POLICIES), base)
        for policy in POLICIES:
            paths = [base / policy / f"{policy}-{years}.json" for years in YEARS]
            rows = list(verify_slots(paths))
            check(len(rows) == len(YEARS), policy)
            for path, facts, years in zip(paths, rows, YEARS):
                expected, = [r for r in manifest if r["policy"] == policy and int(r["years"]) == years]
                check(expected == {k: "" if v is None else str(v) for k, v in facts.items()}, path)
                check(expected["sha256"].lower() == hashlib.sha256(path.read_bytes()).hexdigest(), path)
                replay = f"seed{seed}-{path.stem}.log"
                lines = [(root / series / replay).read_text().splitlines()[-1]
                         for series in ("after-load", "final-load", "remote-load")]
                check(len(set(lines)) == 1 and re.fullmatch(
                    rf"SAVE REPLAY PASS {2026 + years}-07-02 [0-9A-F]{{64}}", lines[0]), replay)
        print(f"Seed {seed} passed with {len(manifest)} validated checkpoints and matching next days.")


def runtime(root):
    def read(name):
        text = (root / name).read_text()
        check(not re.search(r"ERROR:|Missing interface key:|Unhandled exception", text), name)
        return text

    tasks = json.loads(read("full-suite/tasks.json"))
    names = {name for _, _, name, _ in tasks}
    check(len(names) == len(tasks) == 129, "Incomplete or repeated standalone route")
    for folder, count in (("full-suite", 129), ("membership", 7), ("catalogue", 14), ("region", 6)):
        passed = read(folder + ".log").splitlines()
        check(len(set(passed)) == len(passed) == count, folder)
        for route, marker, name, _ in tasks:
            if folder != "full-suite" and "PASS " + name not in passed:
                continue
            check("PASS " + name in passed and marker in read(folder + "/" + name), route)
        check(set(passed) <= {"PASS " + name for name in names}, folder)
    for record in ("priority-start priority-home priority-travel priority-rent learner-en learner-ru "
                   "tradition-en tradition-ru annual-minutes").split():
        check("PASS" in read("live-extra/" + record + ".log"), record)
    check("Live pilot checks passed." in read("extra.log"), "prepared scenarios")
    suites = re.findall(r"Failed:\s+0, Passed:\s+(\d+), Skipped:\s+0,", read("managed-remote.log"))
    check(len(suites) == 2 and sum(map(int, suites)) >= 689, "Managed suite missing or incomplete")
    print(f"Managed tests {sum(map(int, suites))}, standalone {len(names)}, prepared 9, membership reruns 7, catalogue reruns 14, regional reruns 6.")
    for name, marker, count in [
        ("veterans.log", "GODOT VETERAN STORY PASS", 6),
        ("journey.log", "GODOT E03 RESTART PASS", 2),
        ("continuity.log", "GODOT DISPLAY WITHDRAWAL RESTART PASS", 2),
        ("branch-en/run.log", "GODOT TRANSFER PASS EN", 1),
        ("film/branch.log", "GODOT TRANSFER PASS RU", 1),
        ("film/dinner.log", "GODOT PHASE7 WORKWEEK PASS", 1),
        ("film/original.log", "GODOT ARCHIVE CUSTODY PASS", 1),
        ("original-ru/run.log", "GODOT ARCHIVE ORIGINAL PASS", 1),
        ("original-en/run.log", "GODOT ARCHIVE ORIGINAL PASS", 1),
        ("pyramid.log", "Full save after independent checkpoint replay · identical", 1),
        ("remote-pyramid.log", "Full save after independent checkpoint replay · identical", 1),
        ("remote-app-test.log", "EXPORTED SAVE PASS", 2),
        ("remote-app-test.log", "EXPORTED RELOAD PASS", 2),
        ("film/stand.log", "GODOT GRIP STUDY PASS", 1),
        ("visits/run.log", "hours=12 support=60 household+visits=128", 1),
        ("chores/run.log", "hours=12 support=20 household+visits=80", 1),
        ("veteran-ru/run.log", "GODOT VETERAN PASS RU", 1),
        ("final-app-test.log", "EXPORTED SAVE PASS", 2),
        ("final-app-test.log", "EXPORTED RELOAD PASS", 2),
    ]:
        check(read(name).count(marker) == count, name)
    print("Windowed journeys and two exported save/reload cycles passed.")


def scale(root):
    def series(folder):
        lines = (root / (folder + ".log")).read_text().splitlines()
        check(lines[-1] == "SCALE SEASONS PASS", folder)
        rows = list(csv.DictReader(lines[1:-1]))
        check(len(rows) == 8, "Missing year or scale")
        for r in rows:
            path = root / folder / ("g{groups}-r{roster}-{year}".format(**r))
            for suffix in (".json.gz", "-replay.json.gz"):
                digest = hashlib.sha256(Path(str(path) + suffix).read_bytes()).hexdigest()
                check(digest == r["replay_sha256"].lower(), path)
            del r["ms"]
        return rows
    initial = series("fast")
    check(series("scale") == initial, "Optimized seasonal results changed")
    check(initial == series("remote2026"), "Remote review changed seed 2026")
    check(series("fast99") == series("remote99"), "Remote review changed seed 99")
    print("All 16 remote density/year outcomes and 80 stored digests across two seeds passed.")


def contrast(root):
    with (root / "contrast.csv").open(newline="", encoding="utf-8") as source:
        rows = list(csv.DictReader(source))
    check(len(rows) == 20, "Missing organization controls")
    for seed in ("2026", "99"):
        for control in ("standard", "reserve90", "no-charity", "extra-founder", "challenge"):
            for year in ("2", "10"):
                key = (seed, control, year)
                row, = [r for r in rows if (r["seed"], r["control"], r["year"]) == key]
                check(int(row["members"]) > 0 and float(row["cash"]) >= 0, key)
                paths = [root / "scenarios" / ("-".join(key) + suffix)
                         for suffix in (".json.gz", "-repeat.json.gz")]
                check(paths[0].read_bytes() == paths[1].read_bytes(), key)
    print("All 20 organization control records matched replay.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    evidence = parser.parse_args().root
    runtime(evidence)
    scale(evidence)
    contrast(evidence)
    careers(evidence)
    print("PHASE 7 EVIDENCE PASS")
