"""Index explicitly selected native QA evidence for offline review. Never copy campaign slots."""
import argparse
import csv
import hashlib
from pathlib import Path
import re
import subprocess

from phase9_ledger import ROOT, BASE, DOC, require
import phase8_ledger as prior

# Related replays, not additional acceptance of those old requirements.
ROUTES = {
    "01": "S12 S13 S20", "02": "S01 S02 S10 S12", "03": "S02 S03 S05 S06 S16",
    "04": "S04 S05 S10", "05": "S07 S08 S09 S19", "06": "S14", "07": "S06 S11 S15",
    "08": "S03 S12 S22", "09": "S13 S17", "10": "S10 S11 S12", "11": "S15 S20",
    "12": "S17 S18 S19 S20 S21 S22"}
FIELDS = ["source", "scenario", "path", "bytes", "sha256"]


def crosswalk(destination):
    for name in ("TASK_TRACKER", "ACCEPTANCE_MATRIX", "MASTER_PLAN", "CHECKPOINTS"):
        file = DOC / f"PHASE_8_{name}.md"
        blob = subprocess.check_output(["git", "show", BASE+":"+file.relative_to(ROOT).as_posix()], cwd=ROOT)
        require(blob == file.read_bytes(), "Control ledger differs from base")
    history = subprocess.check_output(["git", "rev-list", BASE], cwd=ROOT, text=True).split()
    old, _ = prior.ledger(history)
    with (DOC/"PHASE_9_ACCEPTANCE.csv").open() as stream:
        current = {row["id"]:row for row in csv.DictReader(stream)}
    with destination.open("x", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(["prior", "scope", "scenario", "result", "proof", "commits", "carryover",
                         "related_replays"])
        for key, stage, _, scenario, status, result, links, refs in old:
            carry = "P9-R"+key[-3:] if status != "Implemented" else ""
            require(not carry or carry in current, key)
            targets = ["P9-"+s for s in ROUTES[stage].split()]
            require(all(t in current for t in targets), key)
            writer.writerow([key, status, scenario, result, links, refs, carry, " ".join(targets)])
    print(len(old), "prior rows linked")


def record(root, revision, scenario, name):
    require(re.fullmatch(r"[a-f0-9]{40}", revision), "Expected full commit ID")
    require(re.fullmatch(r"P9-[A-HRS]\w*(?:\.\d+)?", scenario), "Expected a Phase 9 task")
    rel = Path(name)
    require(rel.parts and name == rel.as_posix() and not rel.is_absolute() and
            all(re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_.-]*", s) for s in rel.parts), "Unsafe path")
    path = root / rel
    require(path.resolve() == path and path.is_file(), "Missing or redirected file")
    require(path.suffix in (".png", ".csv", ".log", ".md"), "Not review evidence")
    content = path.read_bytes()
    if path.suffix == ".png":
        require(content.startswith(b"\x89PNG\r\n\x1a\n") and content[-8:-4] == b"IEND", "Invalid capture")
    else:
        text = content.decode("utf-8")
        require(not re.search(r"(?i)(?:/users/|/home/|(?<![a-z])[a-z]:[\\/]|authorization:|bearer |api[_-]?key|"
                              r"password=|-----BEGIN .*PRIVATE KEY|\"FormatVersion\"\s*:)", text),
                "Review log for private content before indexing")
    return [revision, scenario, name, str(len(content)), hashlib.sha256(content).hexdigest()]


def read_index(index):
    root = index.parent.resolve()
    with index.open() as stream:
        reader = csv.reader(stream)
        require(next(reader, []) == FIELDS, "Unexpected columns")
        files = set()
        for row in reader:
            require(len(row) == len(FIELDS) and row[2] not in files, "Duplicate or malformed row")
            require(record(root, *row[:3]) == row, "Evidence differs from index")
            files.add(row[2])
    require(files, "Empty index")
    return len(files)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group(required=True)
    action.add_argument("--prior", type=Path)
    action.add_argument("--verify", type=Path)
    action.add_argument("--index", type=Path)
    parser.add_argument("--revision", default="HEAD")
    parser.add_argument("--task")
    parser.add_argument("files", nargs="*")
    args = parser.parse_args()
    if args.prior:
        crosswalk(args.prior)
        return
    if args.index:
        require(args.task and args.files, "Specify task and relative QA files")
        revision = subprocess.check_output(["git", "rev-parse", "--verify", "--end-of-options",
                                            args.revision+"^{commit}"], cwd=ROOT, text=True).strip()
        require(len(set(args.files)) == len(args.files), "Duplicate paths")
        rows = [record(args.index.parent.resolve(), revision, args.task, f) for f in sorted(args.files)]
        with args.index.open("x", newline="") as stream:
            writer = csv.writer(stream, lineterminator="\n")
            writer.writerow(FIELDS)
            writer.writerows(rows)
    print(read_index(args.index or args.verify), "files verified")


if __name__ == "__main__":
    main()
