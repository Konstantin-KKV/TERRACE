"""Verify the Phase 9.1 review register against the frozen Phase 9 baseline."""
import argparse
from collections import Counter
import csv
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]
DOC = ROOT / "docs/production"
STATES = {"Planned", "In progress", "Implemented-Unverified", "Verified-Scenario",
          "Human-Review-Pending", "Visual-Review-Pending", "Blocked"}


def require(test, message):
    if not test:
        raise ValueError(message)


def table(name):
    with (DOC / name).open(encoding="utf-8", newline="") as stream:
        rows = list(csv.DictReader(stream))
    data = {r["id"]: r for r in rows}
    require(rows and len(rows) == len(data), f"Empty or repeated IDs in {name}")
    return data


def verify(kit=None):
    old = table("PHASE_9_ACCEPTANCE.csv")
    data = table("PHASE_9_1_TRACKER.csv")
    vis = [f"VIS-{i:02}" for i in range(1, 36)] + [f"X{i:02}" for i in range(1, 5)]
    maps = [f"MAP-{i:02}" for i in range(1, 13)]
    require(len(old) == 254 and set(data) == set(old).union(vis, maps), "Coverage changed")
    for key, row in data.items():
        required = "priority wave title depends source criterion route code original_ids verification risk".split()
        require(row["status"] in STATES and row["wave"] in list("ABCDEFG"), key)
        require(all(row[k].strip() for k in required) and None not in row, key)
        require(set(row["original_ids"].split()) <= set(old), key)
        if key in old:
            src = old[key]
            for a, b in (("original_status", "status"), ("criterion", "source_clause"),
                         ("title", "deliverable"), ("verification", "verification"), ("depends", "requires")):
                require(row[a] == src[b], key + " changed " + b)
        else:
            for path in row["code"].split():
                require((ROOT / path).is_file(), key + " entry point " + path)
            if key in vis:
                require(set(row["route"].split()) <= set(maps), key)
                if kit:
                    name, line = row["source"].rsplit(":", 1)
                    text = (kit / name).read_text(encoding="utf-8").splitlines()
                    i = int(line) - 1
                    require(key in text[i] and row["title"] in text[i], key)
                    if text[i].startswith("## "):
                        j = next(j for j in range(i+1, len(text)) if text[j].startswith("#"))
                        criterion = " ".join(s.strip() for s in text[i+1:j] if s.strip())
                    else:
                        criterion = text[i].split(".** ", 1)[1]
                    require(row["criterion"] == criterion, key + " criterion drift")
            else:
                require(set(row["depends"].split()) == {v for v in vis if key in data[v]["route"].split()}, key)
                if kit:
                    require((kit / row["source"]).is_file(), key)
        if row["status"] == "Verified-Scenario":
            require(all(row[k].strip() for k in ("change", "scenario", "revision", "result", "evidence")), key)
            require(re.fullmatch("[0-9a-f]{8,40}", row["revision"]), key)
            require((ROOT / row["evidence"].split("#")[0]).is_file(), key)
            subprocess.run(["git", "merge-base", "--is-ancestor", row["revision"], "HEAD"], cwd=ROOT, check=True)
    for label, keys in (("Work", vis), ("References", maps), ("Inherited", old)):
        print(label, dict(Counter(data[k]["status"] for k in keys)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--kit", type=Path)
    verify(parser.parse_args().kit)
