"""Cross-check the Phase 8 ledger and an optional private recovery. No release action."""
from collections import Counter
import argparse
import csv
from pathlib import Path
import re
import subprocess

from phase8_native import digest

ROOT = Path(__file__).resolve().parents[2]
DOC = ROOT / "docs" / "production"
IDS = [f"P8-{i:03d}" for i in range(1, 791)]


def require(ok, message):
    if not ok:
        raise ValueError(message)


def document(name):
    return (DOC / f"PHASE_8_{name}.md").read_text(encoding="utf-8")


def rows(data, width):
    records = [[x.strip() for x in line.split("|")[1:-1]] for line in data.splitlines() if line.startswith("| P8-")]
    require(all(len(row) == width and all(row) for row in records), "malformed register row")
    require([row[0] for row in records] == IDS, "expected exactly P8-001 to P8-790, in order")
    return records


def resolve(ref, history, checkpoints):
    require(re.fullmatch(r"[a-f0-9]{7,40}", ref), f"invalid revision {ref}")
    matches = [sha for sha in history if sha.startswith(ref)]
    require(len(matches) == 1, f"missing or ambiguous revision {ref}")
    require(any(matches[0].startswith(x) for x in checkpoints), f"unrecorded revision {ref}")
    return matches[0]


def check_row(task, acceptance, chapters):
    key, _, phase, _, _, status, outcome, sources, commits = task
    require(key == acceptance[0] and phase == acceptance[1] and re.fullmatch("0[1-9]|1[0-2]", phase), f"{key} milestone")
    require(status in ("Implemented", "Partial", "Blocked"), f"{key} status")
    require(acceptance[-1] == outcome or acceptance[-1].startswith(outcome + " · "), f"{key} acceptance")
    anchor = re.fullmatch(r"\[(V\d{3})\]\(#(v\d{3})\)", acceptance[2])
    require(anchor and anchor[1] in chapters and anchor[1].lower() == anchor[2], f"{key} scenario")
    require(sources.startswith(f"[{anchor[1]}](PHASE_8_MASTER_PLAN.md#{anchor[2]})"), f"{key} plan")
    if status == "Implemented" and outcome != "Recheck":
        require(" · " in sources and commits != "e207e86", f"{key} missing implementation evidence")
        require(outcome not in {"Partial", "Blocked"}, f"{key} conflicting outcome")
    return anchor[1]


def ledger(history):
    tracker = rows(document("TASK_TRACKER"), 9)
    matrix = document("ACCEPTANCE_MATRIX")
    acceptance = rows(matrix, 5)
    plan = document("MASTER_PLAN")
    scenarios = [re.findall(r"^### (V\d{3})\s*$", text, re.M) for text in (plan, matrix)]
    require(scenarios[0] == scenarios[1] and len(set(scenarios[0])) == len(scenarios[0]), "scenario headings differ")
    recorded = {ref for line in document("CHECKPOINTS").splitlines() if line.startswith("| ")
                for ref in re.findall(r"\b[a-f0-9]{7,40}\b", line)}
    index = {}
    output = []
    for task, row in zip(tracker, acceptance):
        chapter = check_row(task, row, scenarios[0])
        for link in re.findall(r"\]\(([^)#]+)", task[7] + " " + row[4]):
            path = (DOC / link).resolve()
            require(path.is_relative_to(ROOT) and path.is_file(), f"{row[0]} missing link {link}")
        refs = task[-1].split(", ")
        for ref in refs:
            if ref not in index:
                index[ref] = resolve(ref, history, recorded)
        flag = "Recheck" if task[6] == "Recheck" else task[5]
        output.append([task[0], task[2], task[3], chapter, flag, task[6], task[7], " ".join(index[x] for x in refs)])
    require(set(scenarios[0]) == {line[3] for line in output}, "unassigned scenario")
    return output, index


def results(text):
    suites = {}
    require(not re.search(r"^\s*(Failed!|Failed |Aborted|Test Run Aborted)", text, re.M), "failed test in recovery")
    for line in text.splitlines():
        if not line.startswith("Passed!"):
            continue
        match = re.fullmatch(r"Passed!\s+- Failed:\s*0, Passed:\s*(\d+), Skipped:\s*0, Total:\s*(\d+), Duration: .* - Terrace\.(Simulation|Persistence)\.Tests\.dll \(net8\.0\)", line.rstrip())
        require(match and int(match[1]) > 0 and match[1] == match[2] and match[3] not in suites, "unexpected test summary")
        suites[match[3]] = int(match[1])
    require(set(suites) == {"Simulation", "Persistence"}, "incomplete test run")
    return suites


def recovery(folder, history):
    revision = (folder / "REVISION.txt").read_text().split()[0]
    require(revision in history, "recovery revision outside this branch")
    files = set()
    for entry in (folder / "SHA256SUMS").read_text().splitlines():
        sha, name = entry.split("  ", 1)
        require(Path(name).name == name and name not in files, "invalid manifest entry")
        path = folder / name
        require(not path.is_symlink() and path.is_file() and digest(path) == sha, f"changed evidence {name}")
        files.add(name)
    needed = {"restore-build.log", "restore-test.log", "bundle-verify.log", "fsck.log", "TERRACE-P8-preview.zip",
              "TERRACE-P8-gallery.zip", "REVISION.txt", "CHANGES.txt", "COMMITS.txt", f"TERRACE-{revision[:8]}.bundle"}
    require(needed <= files, f"missing recovery files {needed - files}")
    require("Build succeeded." in (folder / "restore-build.log").read_text(), "build not confirmed")
    require(revision in (folder / "bundle-verify.log").read_text(), "different bundle revision")
    require("Complete repository verified" in (folder / "fsck.log").read_text(), "unverified recovery")
    return revision, results((folder / "restore-test.log").read_text()), len(files)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--recovery", type=Path)
    parser.add_argument("--export", type=Path, help="new local CSV containing the complete evidence index")
    args = parser.parse_args()
    history = subprocess.check_output(["git", "rev-list", "HEAD"], cwd=ROOT, text=True).split()
    output, index = ledger(history)
    print("Working ledger at", history[0][:8], len(output), "requirements,", len(set(index.values())), "unique commits")
    print(dict(Counter(row[4] for row in output)))
    for group in ("Recheck", "Partial", "Blocked"):
        pending = [row[0] for row in output if row[4] == group]
        if pending:
            print(group, " ".join(pending))
    if args.recovery:
        revision, suites, count = recovery(args.recovery, history)
        print("Verified recovery", revision[:8], suites, count, "files")
        ancestry = set(subprocess.check_output(["git", "rev-list", revision], cwd=ROOT, text=True).split())
        later = {row[0] for row in output if not set(row[-1].split()) <= ancestry}
        print("IDs with references newer than this recovery", len(later))
    if args.export:
        with args.export.open("x", encoding="utf-8", newline="") as stream:
            writer = csv.writer(stream)
            writer.writerow(["id", "milestone", "dependencies", "scenario", "state", "outcome", "links", "commits"])
            writer.writerows(output)
    print("Checks traceability only. Visual review, external evidence and distribution rights are separate.")


if __name__ == "__main__":
    main()
