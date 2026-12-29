"""Cross-check live hearing logs against each dated checkpoint, then aggregate paired outcomes."""
import csv
import hashlib
import itertools
from collections import Counter, defaultdict
from datetime import date
from pathlib import Path
import sys

CLIMATES = ("Deliberate", "Standard", "Volatile")
SEEDS = (*range(16), 83, 99)
HORIZONS = (1, 5, 10, 25, 50)
ARMS = ("False", "True")


def require(ok, context):
    if not ok:
        raise ValueError(f"Inconsistent policy evidence at {context}")


def key(row):
    return row["climate"], int(row["seed"]), row["filed"]


def measure(terms, snapshots):
    groups = defaultdict(list)
    for row in terms:
        groups[key(row)].append(row)
    samples = {}
    for row in snapshots:
        reference = key(row) + (int(row["years"]),)
        require(reference not in samples, reference)
        samples[reference] = row
    require(set(samples) == set(itertools.product(CLIMATES, SEEDS, ARMS, HORIZONS)), "checkpoint grid")
    require(set(groups) == set(itertools.product(CLIMATES, SEEDS, ARMS)), "terms grid")
    for group, decisions in groups.items():
        seen = set()
        scope = "Ground"
        last = date.min
        for position, row in enumerate(decisions, 1):
            opened, adopted, applied = [date.fromisoformat(row[k]) for k in ("opened", "adopted", "effective")]
            require(int(row["ordinal"]) == position and opened > last and row["before"] == scope, (group, position))
            require((adopted-opened).days == 21 and (applied-adopted).days == 14, (group, position))
            for field in ("decision", "implementation"):
                identity = row[field]
                require(len(identity) == 32 and int(identity, 16) and identity not in seen, group)
                seen.add(identity)
            last, scope = applied, row["after"]
        require(last <= date(2076, 7, 1), group)
        for years in HORIZONS:
            sample = samples[group + (years,)]
            cutoff = date(2026+years, 7, 1).isoformat()
            series = [d for d in decisions if d["effective"] <= cutoff]
            counts = Counter(d["ruling"] for d in series)
            restored = any(d["before"] == "Repealed" and d["ruling"] == "Restore" for d in series)
            check = dict(date=cutoff, first=decisions[0]["ruling"], scope=series[-1]["after"], terms=len(series),
                         retained=counts["Retain"], changed=sum(d["before"] != d["after"] for d in series),
                         suspended=bool(counts["Suspend"]), repealed=bool(counts["Repeal"]), reinstated=restored,
                         continuous=not (counts["Suspend"] or counts["Repeal"]))
            for field, value in check.items():
                require(str(value) == sample[field], (group, years, field))
            require(len(sample["digest"]) == 64 and int(sample["digest"], 16), group)
    for climate, seed in itertools.product(CLIMATES, SEEDS):
        a, b = [groups[climate, seed, arm][0] for arm in ARMS]
        require(int(b["submissions"]) == int(a["submissions"]) + 1 and a["unserved"] == b["unserved"], (climate, seed))
    for climate, years in itertools.product(CLIMATES, HORIZONS):
        pairs = [[samples[climate, seed, arm, years] for arm in ARMS] for seed in SEEDS]
        yield dict(climate=climate, years=years, pairs=len(pairs),
                   firstChange=sum(a["first"] != b["first"] for a, b in pairs),
                   differentScope=sum(a["scope"] != b["scope"] for a, b in pairs),
                   **{arm + ('unchanged' if metric == 'changed' else metric): sum(pair[i][metric] == truth for pair in pairs)
                      for i, arm in enumerate(("noReport_", "report_"))
                      for metric, truth in [("changed", "0"), ("continuous", "True"), ("suspended", "True"),
                                            ("repealed", "True"), ("reinstated", "True")]})


def run(folder, target):
    folder = Path(folder)
    with (folder / "rulings.csv").open() as details, (folder / "horizons.csv").open() as periods:
        rows = list(measure(csv.DictReader(details), csv.DictReader(periods)))
    for path in [folder / "rulings.csv", folder / "horizons.csv"]:
        print(path.name, hashlib.sha256(path.read_bytes()).hexdigest())
    with Path(target).open("x", newline="") as out:
        writer = csv.DictWriter(out, fieldnames=rows[0].keys(), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    print("Validated 540 checkpoints in 54 campaign pairs")


if __name__ == "__main__":
    run(*sys.argv[1:])
