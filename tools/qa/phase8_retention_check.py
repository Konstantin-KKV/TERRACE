"""Reconcile each individual change against paid away journeys in a completed Phase 8 pilot grid."""
import argparse
from collections import Counter, defaultdict
import csv
import gzip
import hashlib
import json
from pathlib import Path

from phase71_results import require

REPORT = Path(__file__).resolve().parents[2] / "docs" / "production" / "PHASE_8_STRATEGY_BALANCE.csv"
REVIEW = ("RotaGrievance", "RotaRepaired", "RotaLeave", "RotaReturn", "RotaResigned")


def verify(file, row):
    raw = file.read_bytes()
    require(hashlib.sha256(raw).hexdigest() == row["sha256"], f"Wrong file {file}")
    state = json.loads(gzip.decompress(raw))
    owner = state["SelectedOrganizationId"]
    members = next(g["Members"] for g in state["Organizations"] if g["Id"] == owner)
    seasons = {s["Id"]: s for s in state["Seasons"] if s.get("CompletedOn")}
    paid = {p["Outcome"]["HistoryId"]: p for p in state["MatchdayPlans"]
            if p["OrganizationId"] == owner and p.get("Outcome") and p["Venue"] == 1 and p["Cost"] > 0}
    fixtures = {f: s for s in seasons.values() for f in s["FixtureIds"]}
    served = defaultdict(Counter)
    missed = defaultdict(Counter)
    for plan in paid.values():
        if term := fixtures.get(plan["FixtureId"]):
            served[term["Id"]].update(plan["Outcome"]["AttendeeIds"])
    history = [h for h in state["History"] if h["RelatedEntityIds"] and h["RelatedEntityIds"][0] == owner]
    index = {entry["Id"]: entry for entry in history}
    for note in history:
        if note["Type"] == "RotaUncovered":
            ids = note["RelatedEntityIds"]
            plan = paid[ids[1]]
            require(set(ids[2:]).issubset(plan["Outcome"]["LeftBehindIds"]), "Unproven missed paid trip")
            if term := fixtures.get(plan["FixtureId"]):
                missed[term["Id"]].update(ids[2:])
    recent = {}
    cleared = {}
    events = Counter()
    for note in history:
        kind = note["Type"]
        if kind not in REVIEW:
            continue
        _, who, term, proof = note["RelatedEntityIds"]
        year = int(note["Date"][:4])
        require(note["RestrictedTo"] == [owner] and seasons[term]["CompletedOn"] == note["Date"],
                "Review outside the member's private season")
        attended = served[term][who]
        missing = missed[term][who]
        events[kind] += 1
        if kind == "RotaGrievance":
            evidence = index[proof]
            ids = evidence["RelatedEntityIds"]
            require(evidence["Type"] == "RotaUncovered" and who in ids[2:] and missing > attended
                    and paid[ids[1]]["FixtureId"] in seasons[term]["FixtureIds"], "Wrong member or season")
            if attended:
                window = [s for s in seasons.values() if s["CompetitionId"] == seasons[term]["CompetitionId"]
                          and year-5 < int(s["CompletedOn"][:4]) <= year and s["CompletedOn"] > cleared.get(who, "")]
                unserved = sum(missed[s["Id"]][who] > served[s["Id"]][who] for s in window)
                require(unserved >= 3, "Single trip triggered a recurring issue or recycled previous misses")
                events["partial"] += 1
        else:
            old = recent[who]
            delta = year - int(old["Date"][:4])
            if kind == "RotaRepaired":
                require(old["Type"] == "RotaGrievance" and attended > 0 and attended >= missing
                        and who in paid[proof]["Outcome"]["AttendeeIds"]
                        and paid[proof]["FixtureId"] in seasons[term]["FixtureIds"], "Unsupported repair")
                cleared[who] = note["Date"]
            elif kind == "RotaLeave":
                require(old["Type"] == "RotaGrievance" and delta == 1 and proof == old["Id"]
                        and missing > attended, "Break without a further season of failed coverage")
            else:
                require(old["Type"] == "RotaLeave" and delta >= 1 and proof == old["Id"], "No prior break")
                if kind == "RotaReturn":
                    cleared[who] = note["Date"]
                else:
                    require(delta >= 2 and members[who] == 7, "Premature or unrecorded departure")
        recent[who] = note
    require(events["RotaResigned"] == int(row["exits"]) and events["RotaGrievance"] == int(row["missed_season_disputes"]), "Receipt totals disagree")
    return dict(partial_requests=events["partial"], repaired=events["RotaRepaired"], breaks=events["RotaLeave"], returns=events["RotaReturn"])


def key(row):
    return row["seed"], row["policy"], row["year"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("grid", type=Path)
    args = parser.parse_args()
    with REPORT.open() as file:
        old = {key(r): r for r in csv.DictReader(file) if r["run"] == "after"}
    with (args.grid / "strategy.csv").open() as file:
        rows = list(csv.DictReader(file))
    require(len(rows) == len(old) == 160 and {key(r) for r in rows} == set(old), "Unmatched starts")
    for row in rows:
        seed, policy, horizon = key(row)
        before = old[key(row)]
        row.update({"before_" + k: before[k] for k in ("active", "exits", "cash", "attendance", "unused_paid")})
        row["unchanged"] = int(before["sha256"] == row["sha256"])
        path = args.grid / f"seed{seed}" / policy / f"{policy}-{horizon}.json"
        row.update(verify(path, row))
    with (args.grid / "retention.csv").open("x", encoding="utf-8", newline="") as output:
        writer = csv.DictWriter(output, fieldnames=rows[0].keys(), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    print("RETENTION PASS", len(rows), "checkpoints")


if __name__ == "__main__":
    main()
