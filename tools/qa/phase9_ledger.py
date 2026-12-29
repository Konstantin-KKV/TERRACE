"""Verify the Phase 9 dependency graph and render its compact task register."""
import argparse
import csv
import hashlib
from collections import Counter
from graphlib import TopologicalSorter
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]
DOC = ROOT / "docs/production"
BASE = "c223eb4e1efe0185d6c57711572fbfb2a28cf52c"
STATES = ("Planned", "Implemented-Unverified", "Verified-Scenario", "Visual-Review-Pending",
          "Human-Review-Pending", "Blocked", "Deferred-with-reason")
SPANS = "75-82 84 89-95 98-103 106-113 116-117 120 125-126 129-134 137-141 143 148-153 156-162 165-169 172-176 179 183-190 194 197-201 204-209 212-217 222-230 233-236 239-243 246-249 253-260 265-271 274-282 285-288 293-297 300 302-311 314 318-324 329-334 337-339 342-349 353-358 364-385"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def verify(rows, source=None):
    seen = set()
    graph = {}
    groups = set()
    lines = Counter()
    gaps = {}
    old = subprocess.check_output(["git", "show", BASE + ":docs/production/PHASE_8_TASK_TRACKER.md"],
                                  cwd=ROOT, text=True)
    for line in old.splitlines():
        if line.startswith("| P8-"):
            key, title, _, _, _, state, *_ = [value.strip() for value in line.split("|")[1:]]
            if state != "Implemented":
                gaps["P9-R" + key[-3:]] = key + " " + title
    require(len(gaps) == 29, "Phase 8 base changed")
    for item in rows:
        key, group = item["id"], item["group"]
        require(key not in seen and re.fullmatch("P9-" + re.escape(group) + r"(\.\d\d)?", key), key)
        seen.add(key)
        groups.add(group)
        deps = item["requires"].split() if item["requires"] != "-" else []
        graph.setdefault(group, set()).update(deps)
        require(item["status"] in STATES and all(item[c] for c in
                ("deliverable", "verification", "source_clause", "evidence")), key)
        path = Path(item["evidence"])
        require(not path.is_absolute() and ".." not in path.parts, key)
        if item["status"] != "Planned":
            require(item["scope"], f"{key} needs a scope or blocker")
        if item["status"] == "Verified-Scenario":
            require(path.parts[:2] == ("docs", "qa") and (ROOT/path).is_file(), f"{key} report")
        if group.startswith("R"):
            require(gaps.pop(key, None) == item["deliverable"], key)
            continue
        n = int(item["line"])
        lines[n] += 1
        if source:
            require(item["source_clause"] in source[n-1], key + " source mismatch")
    require(not gaps, "Missing carryovers")
    expected = Counter(n for span in SPANS.split() for n in range(
        int(span.split("-")[0]), int(span.split("-")[-1])+1))
    expected[116], expected[120] = 9, 2
    require(lines == expected, str((lines-expected, expected-lines)))
    require({s for s in groups if s.startswith("S")} == {f"S{i:02}" for i in range(1, 23)}, "Scenarios")
    require(set(TopologicalSorter(graph).static_order()) == groups, "Unknown dependency")


def render(rows):
    counts = Counter(r["status"] for r in rows)
    out = ["# Phase 9 · Task register", "",
           "Generated from [acceptance](PHASE_9_ACCEPTANCE.csv) with `python3 -B tools/qa/phase9_ledger.py --write`.",
           "See [plan](PHASE_9_MASTER_PLAN.md) for gates and [state](PHASE_9_STATE.md) for the next run.",
           "", " · ".join(f"{counts[k]} {k}" for k in STATES), "",
           "| ID | Deliverable | Needs | Status | Evidence or open scope |", "|---|---|---|---|---|"]
    for row in rows:
        ref = row["evidence"]
        note = row["scope"] or ref
        if ref.startswith("docs/qa/"):
            note = f"[Proof](../qa/{ref[8:]}) · {note}"
        out.append("| " + " | ".join(x.replace("|", " / ") for x in
                   (row["id"], row["deliverable"], row["requires"], row["status"], note)) + " |")
    return "\n".join(out) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    source = None
    if args.source:
        require(hashlib.sha256(args.source.read_bytes()).hexdigest() ==
                "b4891a8ea3e7f8e425e79c90764143d09c1d0ecb3826e67ac943e0d2fb1a8d1f", "Directive edition")
        source = args.source.read_text().splitlines()
    with (DOC/"PHASE_9_ACCEPTANCE.csv").open(newline="") as stream:
        rows = list(csv.DictReader(stream))
    verify(rows, source)
    tracker = DOC/"PHASE_9_TASK_TRACKER.md"
    content = render(rows)
    if args.write:
        tracker.write_text(content)
    require(content == tracker.read_text(), "Stale tracker")
    print(len(rows), "rows", dict(Counter(r["status"] for r in rows)))


if __name__ == "__main__":
    main()
