"""Audit the saved openings, checkpoint receipts and age-only forks in one StartGrid run."""
import argparse
import csv
import gzip
import hashlib
import json
from collections import Counter, defaultdict
from decimal import Decimal
from pathlib import Path

YEARS = {0, 1, 5, 10, 25, 50}
ARMS = {"original", "standard", "younger", "older", "low", "rotated", "room", "fitted"}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def verify(folder):
    with folder.with_suffix(".csv").open(encoding="utf-8", newline="") as stream:
        rows = list(csv.DictReader(stream))
    regions = folder.name.startswith("regions")
    arms = {"pyramid"} if regions else ARMS
    grouped = defaultdict(list)
    for row in rows:
        grouped[row["arm"], int(row["year"])].append(row)
    require(set(grouped) == {(arm, y) for arm in arms for y in YEARS}, f"Incomplete {folder}")
    for (arm, year), receipts in grouped.items():
        name = f"{arm}-{year}"
        path = folder / (name + ".json.gz")
        digest = hashlib.sha256(path.read_bytes()).hexdigest().upper()
        require(hashlib.sha256((folder / (name + "-replay.json.gz")).read_bytes()).hexdigest().upper() == digest,
                f"Replay mismatch at {name}")
        require(len(receipts) == len({r["group"] for r in receipts}) == (12 if regions else 1),
                f"Duplicate or absent group in {name}")
        for receipt in receipts:
            require(receipt["sha256"] == digest and int(receipt["bytes"]) == path.stat().st_size
                    and folder.name.endswith(receipt["seed"]), f"Receipt mismatch at {name}")
    print(folder.name, len(grouped), "checkpoint pairs verified")
    return grouped


def read(folder, name):
    with gzip.open(folder / (name + ".json.gz")) as stream:
        return json.load(stream)


def age_forks(folder):
    rows = verify(folder)
    for arm, start_age in (("standard", 33), ("younger", 18), ("older", 58)):
        first = read(folder, arm + "-0")
        founders = [c for c in first["Characters"] if c["Id"].startswith("ee720001-")]
        require(len(founders) == 10 and sorted(2026 - int(c["BirthDate"][:4]) for c in founders)
                == list(range(start_age, start_age + 10)), f"Invalid age spread for {arm}")
        for c in founders:
            c["BirthDate"] = "<matched>"
        if arm == "standard":
            baseline = first
        require(baseline == first, f"Unmatched opening for {arm}")
        last = read(folder, arm + "-50")
        receipt = rows[arm, 50][0]
        group = next(g for g in last["Organizations"] if g["Id"] == receipt["group"])
        states = Counter(group["Members"][c["Id"]] for c in founders)
        if arm == "older":
            require(states[6] > 0 and states[6] + states[7] == 10, "Senior membership still on regular duties")
        print(arm, "visits", receipt["visits"], "cash", receipt["cash"],
              "added members retired/inactive", states[6], "former", states[7])


def regional_cohorts(folder, previous=None):
    rows = verify(folder)
    if previous:
        older = verify(previous)
        for year in (0, 1):
            require(rows["pyramid", year][0]["sha256"] == older["pyramid", year][0]["sha256"],
                    f"Regional forks diverged before the policy change at year {year}")
    else:
        older = None
    first = read(folder, "pyramid-0")
    selected = first["SelectedOrganizationId"]
    def account(entries, year):
        controlled = [r for r in entries["pyramid", year] if r["controlled"] == "True"]
        require(len(controlled) == 1 and controlled[0]["group"] == selected, "Regional owner changed")
        return controlled[0]

    for year in sorted(YEARS):
        entry = account(rows, year)
        require(entry["plans"] == "0" and entry["registered"] == "4", "Regional comparison is no longer idle")
        print("selected", year, "cash", entry["cash"],
              "before " + account(older, year)["cash"] if older else "")
    if older:
        def autonomous(entries):
            return {(year, row["group"]): {k: v for k, v in row.items()
                    if k not in ("sha256","bytes","advance_ms")}
                    for (_, year), batch in entries.items() for row in batch if row["group"] != selected}
        require(autonomous(older) == autonomous(rows), "Remote group metrics changed in the matched regional control")
        print(len(autonomous(rows)), "autonomous rows matched")
    sample = read(folder, "pyramid-5")
    dates = [event["Date"] for event in sample["History"] if event["Type"] == "MembershipDuesPaused"
             and event["RestrictedTo"] == [selected] and event["RelatedEntityIds"] == [selected]]
    require(dates == ["2028-10-01"], "Missing, early or repeated pause on the first covered call")
    charges = [receipt for receipt in sample["Transactions"] if receipt["Destination"] == selected
               and receipt["Category"] == "Membership dues"]
    balance = Decimal(account(rows, 0)["cash"]) + sum(Decimal(str(t["Amount"])) for t in charges)
    require(len(charges) == 26 and max(t["Date"] for t in charges) == "2028-09-01"
            and all(Decimal(account(rows, y)["cash"]) == balance for y in (5,10,25,50)),
            "A passive regional group continued to collect despite complete coverage")
    leagues = {club: league["CompetitionName"] for league in first["Seasons"] for club in league["ParticipantClubIds"]}
    starts = {g["Id"]: leagues[g["ClubId"]] for g in first["Organizations"] if g["ClubId"] in leagues}
    totals = defaultdict(Counter)
    for row in rows["pyramid", 50]:
        if row["group"] == selected:
            continue
        cohort = starts[row["group"]]
        totals[cohort].update({k: Decimal(row[k]) for k in ("registered","visits","missed","inactive","cash","opening")})
        totals[cohort].update({"groups": 1})
    require(len(totals) == 3, "Missing a starting league")
    for league, values in sorted(totals.items()):
        print(league, " ".join(f"{key}={value}" for key, value in values.items()))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="StartGrid output for the North runs")
    parser.add_argument("--corrected", type=Path, help="Regional rerun only. Use the root as its prior control.")
    args = parser.parse_args()
    for seed in (99, 2026):
        age_forks(args.root / f"founders{seed}")
    regional_cohorts((args.corrected or args.root) / "regions2026",
                     args.root / "regions2026" if args.corrected else None)
