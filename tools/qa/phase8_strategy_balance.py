"""Measure workload and actual choices in the recurring pilot. Uses fresh isolated saves."""
import argparse
import csv
import gzip
import json
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from datetime import date
from pathlib import Path

from phase72_campaigns import EXTRA, PAIR, run
from phase72_results import require, trajectory

PAIR_POLICIES = ("controlled", "balanced", "targeted", "conservative", "creative", "community")
GRID = [(seed, role) for seed in PAIR + EXTRA
        for role in ("expansion", "decentralized") + (PAIR_POLICIES if seed in PAIR else ())]
FIELDS = ("seed policy year registered active inactive exits retirements successions cash attendance "
          "unused_paid excluded missed_season_disputes appointed delivered uncovered quiet_active "
          "event_kinds distinct_answers community publications full partial sha256").split()


def decisions(folder):
    with gzip.open(folder / f"{folder.name}-50.json") as source:
        state = json.load(source)
    owner = state["SelectedOrganizationId"]
    fixtures = {f["Id"]: f for f in state["Fixtures"] if f.get("Result")}
    people = {c["Id"]: (c["Name"], c["BirthDate"]) for c in state["Characters"]}
    records = [e for e in state["History"] if e["RelatedEntityIds"] and e["RelatedEntityIds"][0] == owner]
    assigned = {e["RelatedEntityIds"][2]: e["RelatedEntityIds"][1] for e in records if e["Type"] == "RotaDelivered"}
    busy = {e["RelatedEntityIds"][2]: e["RelatedEntityIds"][1] for e in records if e["Type"] == "RotaFollowUp"}
    short = {e["RelatedEntityIds"][1]: set(e["RelatedEntityIds"][2:]) for e in records if e["Type"] == "RotaUncovered"}
    visits = [p for p in state["MatchdayPlans"] if p["OrganizationId"] == owner and p.get("Outcome")]
    streak = record = overloaded = 0
    last = None
    work = []
    for plan in sorted((p for p in visits if p["Venue"] == 1), key=lambda p: p["Outcome"]["ResolvedOn"]):
        visit = plan["Outcome"]
        day = date.fromisoformat(visit["ResolvedOn"])
        key = visit["HistoryId"]
        lead = assigned.get(key)
        require(not (lead and key in busy), "simultaneous work and handoff")
        if lead:
            require(lead in visit["AttendeeIds"], "absent coordinator")
        missed = short.get(key, set())
        require(missed.issubset(visit["LeftBehindIds"]), "claimed shortage without a missed passenger")
        pending = set()
        for when, who, names in reversed(work):
            if (day - when).days > 35:
                break
            if when < day and who == (lead or busy.get(key)):
                pending.update(names)
        overloaded += int(bool(lead) and len(pending) >= 4)
        if key in busy:
            require(len(pending) >= 2, "handoff without a previous short list")
        if lead and missed:
            work.append((day, lead, missed))
        streak = (streak + 1 if lead == last else 1) if lead and missed else 0
        record = max(record, streak)
        last = lead

    # Generated IDs change as histories diverge. Match commercial terms, fixture
    # and result, person and intake route, and actual agenda dates separately.
    match = dict(
        orders=Counter((fixtures[p["FixtureId"]]["Date"], p["Venue"], p["ConfirmedOn"], p["OptionId"],
                        p["Capacity"], p["Cost"]) for p in visits),
        games=Counter((f["Date"], f["HomeClubId"], f["AwayClubId"], f["Result"]["HomeGoals"],
                       f["Result"]["AwayGoals"]) for f in fixtures.values()),
        intake=Counter((people[e["CharacterId"]], e["NominatedOn"], e.get("ResolvedOn"), e.get("AdmittedBy"))
                       for e in state["MembershipCandidacies"] if e["OrganizationId"] == owner),
        agenda=Counter((e["TriggeredOn"], e["DefinitionId"], e.get("ResolvedOn"), e.get("SelectedChoiceId"))
                       for e in state["TriggeredEvents"] if e["OrganizationId"] == owner))
    return dict(streak=record, overloaded=overloaded, handoffs=len(busy)), match


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("harness", type=Path)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--inspect", action="store_true", help="read completed grid without running new campaigns")
    parser.add_argument("--strict", action="store_true", help="require the follow-up limit, after the remedy")
    args = parser.parse_args()
    if not args.inspect:
        args.folder.mkdir(parents=True, exist_ok=False)
        with ThreadPoolExecutor(max_workers=2) as pool:
            if not all(pool.map(lambda p: run(args.harness, args.folder, *p), GRID)):
                raise SystemExit("Campaign failure")
    rows = []
    for seed, policy in GRID:
        folder = args.folder / f"seed{seed}" / policy
        for checkpoint in trajectory(folder, "phase8"):
            row = {key: checkpoint[key] for key in FIELDS}
            rows.append(row)
        require(row["year"] == 50, "missing 50-year checkpoint")
        stats, observed = decisions(folder)
        if policy == "expansion":
            reference = observed
        row.update(stats, **{key + "_equal": int(value == reference[key]) for key, value in observed.items()})
        if args.strict:
            require(not stats["overloaded"], f"overloaded coordinator credited in {folder}")
            if policy == "decentralized":
                require(stats["handoffs"] > 0, f"unexercised workload in {folder}")
    with (args.folder / "strategy.csv").open("x", encoding="utf-8", newline="") as output:
        writer = csv.DictWriter(output, fieldnames=rows[-1].keys())
        writer.writeheader()
        writer.writerows(rows)
    print(f"STRATEGY PASS {len(GRID)} campaigns, {len(rows)} reconciled checkpoints")


if __name__ == "__main__":
    main()
