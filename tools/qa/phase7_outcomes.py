#!/usr/bin/env python3
"""Reproduce the two matched pilot series. Read only the checkpoints and print Markdown."""

import argparse
import csv
import gzip
import hashlib
import json
import re
from collections import Counter
from datetime import date
from decimal import Decimal
from pathlib import Path

SEEDS = (2026, 99)
POLICIES = ("passive", "travel", "council", "handover", "defer", "crew", "household", "press", "recovery")
YEARS = (1, 5, 10, 25, 50)
PLAYER = "30000000-0000-0000-0000-000000000004"
NORTH = "20000000-0000-0000-0000-000000000001"
RAIL = "20000000-0000-0000-0000-000000000002"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def roster_spells(world, rows, group, column):
    """Reconstruct periods below the previous peak rather than interpolating between saves."""
    events = []
    for event in world["History"]:
        refs = event["RelatedEntityIds"]
        if event["Type"] == "CandidateAdmitted" and refs[1] == group:
            events.append((event["Date"], 1))
        elif event["Type"] == "NpcAwayMemberLeft" and refs[0] == group:
            events.append((event["Date"], -1))
    events.sort(key=lambda e: e[0])
    size = peak = int(rows[1][column])
    falls = []
    start = None
    for year, prior in zip(YEARS[1:], YEARS):
        for day, delta in events:
            if not rows[prior]["date"] < day <= rows[year]["date"]:
                continue
            size += delta
            if size < peak and start is None:
                start, low = day, size
            if start:
                low = min(size, low)
                if size >= peak:
                    falls.append((start, peak, low, day))
                    start = None
            peak = max(peak, size)
        require(size == int(rows[year][column]), f"Roster mismatch at {rows[year]['date']} for {group}")
    if start:
        falls.append((start, peak, low, None))
    return falls


def read_series(root):
    results = {}
    for seed in SEEDS:
        folder = root / f"seed{seed}"
        with (folder / "comparison.csv").open(encoding="utf-8") as file:
            data = list(csv.DictReader(file))
        require(len(data) == len(YEARS) * len(POLICIES), f"Incomplete index at {folder}")
        for policy in POLICIES:
            rows = {int(r["years"]): r for r in data if r["policy"] == policy}
            require(set(rows) == set(YEARS), f"Missing checkpoints for {policy}")
            log = (folder / f"{policy}.log").read_text(encoding="utf-8")
            require("CAREER HORIZON PASS" in log, f"Unfinished run for {policy}")
            for year in YEARS:
                path = folder / policy / f"{policy}-{year}.json"
                raw = path.read_bytes()
                digest = hashlib.sha256(raw).hexdigest()
                require(digest == rows[year]["sha256"] and digest in log, f"Unverified save {path}")
            world = json.loads(gzip.decompress(raw), parse_float=Decimal)
            career = world["PersonalCareer"]
            out = rows[50].copy()
            require(world["RandomSeed"] == seed and career["CharacterId"]["Value"] == PLAYER
                    and world["CurrentDate"] == "2076-07-01", f"Unmatched endpoint {path}")
            require(career["Health"] == int(out["health"]) and career["FamilySupport"] == int(out["family"]),
                    f"Personal endpoint mismatch at {path}")
            ledger = Counter()
            for t in world["Transactions"]:
                if PLAYER in (t["Source"], t["Destination"]):
                    ledger[t["Category"].removeprefix("Personal: ")] += t["Amount"]
            require(sum(ledger.values()) == Decimal(out["savings"]), f"Balance mismatch at {path}")
            short = re.findall(r"shortWeeks=(\d+) unmet=([\d.]+)", log)
            require(len(short) == len(YEARS), f"Missing settlement intervals at {path}")
            out.update(floor=min(int(r["family"]) for r in rows.values()), ledger=ledger,
                       larger=sum(int(out[key]) > int(rows[1][key]) for key in ("own_size", "other_size")),
                       rests=sum(a["Kind"] == 0 for a in career["Activities"]),
                       shortages=[int(n) for n, _ in short], unmet=sum(Decimal(m) for _, m in short),
                       north=roster_spells(world, rows, NORTH, "other_size"),
                       railway=roster_spells(world, rows, RAIL, "own_size"),
                       events=[e for e in world["History"] if e["Type"] in
                               ("ArchiveSkillPassed", "LeadershipSuccession", "NpcAwayMemberLeft", "CandidateAdmitted")])
            results[policy, seed] = out
    return results


def report(old, new):
    def pair(series, policy, key):
        a, b = [str(series[policy, seed][key]).removesuffix(".0") for seed in SEEDS]
        return a if a == b else f"{a} / {b}"

    def count(series, field, target):
        return sum(int(r[field]) == target for r in series.values())

    print("# Phase 7 · Career outcomes")
    print("\nElena Sokolova at Railway, 1 July 2026 to 1 July 2076. The player policy runs every 14 days. "
          "Arrows compare the previous verified run with the current run. Pairs list seed 2026 then 99. "
          "Equal results appear once. Family low is the minimum **observed** at years 1, 5, 10, 25 and 50. "
          "Values between checkpoints are unknown.")
    print("\n| Policy | Health | Savings | Family low | Family at year 50 | Visits | Railway members | North members |")
    print("|---|---|---|---|---|---|---|---|")
    for p in POLICIES:
        columns = [f"{pair(old, p, k)} → {pair(new, p, k)}" for k in ("health", "savings")]
        columns.extend(pair(new, p, k) for k in ("floor", "family", "attended", "own_size", "other_size"))
        print("| " + " | ".join([p, *columns]) + " |")
    print(f"\nFull health fell from {count(old, 'health', 100)} to {count(new, 'health', 100)} of 18 endpoints. "
          f"Family support reached zero at a checkpoint in {count(new, 'floor', 0)} runs and ended there in "
          f"{count(new, 'family', 0)}. Low support remains a risk even when bills are affordable.")

    print("\n## What changed for the player")
    before, after = old["press", 2026], new["press", 2026]
    def spending(*names):
        return sum(before["ledger"][n] - after["ledger"][n] for n in names)
    bills = spending("Household essentials")
    help_cost = spending("Home help")
    fares = spending("Away express ticket", "Away rail ticket", "Home ticket")
    family = spending("Spend time with family")
    require(bills + help_cost + fares + family == Decimal(before["savings"]) - Decimal(after["savings"]),
            "The press spending explanation needs review")
    print(f"\n* In the seed 2026 press career, {bills} more went to household essentials, {help_cost} more to home help "
          f"and {fares} more to fares. Spending on family visits fell by {-family}. Rest sessions rose from "
          f"{before['rests']} to {after['rests']}. The ledger explains the savings difference. Several systems changed together.")
    recovered = new["recovery", 2026]
    require(all(new["recovery", s]["shortages"] == recovered["shortages"] and
                new["recovery", s]["unmet"] == recovered["unmet"] for s in SEEDS), "Recovery paths diverged")
    print(f"* Both carer runs had {recovered['shortages'][0]} underfunded weeks in year one, leaving "
          f"{recovered['unmet']} of needs unmet. Later intervals had {sum(recovered['shortages'][1:])} short weeks. "
          f"Family support ended at {pair(new, 'recovery', 'family')}.")
    require(all(new["handover", s]["own_size"] == new["defer", s]["own_size"] for s in SEEDS),
            "Handover group sizes diverged")
    require(all(Decimal(new["household", s]["savings"]) == max(Decimal(new[p, s]["savings"]) for p in POLICIES)
                for s in SEEDS) and int(new["household", 2026]["health"]) == min(int(new[p, 2026]["health"]) for p in POLICIES),
            "Household trade-off changed")
    print(f"* Handover produced {pair(new, 'handover', 'stories')} historical lessons against "
          f"{pair(new, 'defer', 'stories')} when deferred. The two policies finished with the same Railway roster size "
          "in each seed. The household route worked " + pair(new, "household", "station_shifts") +
          " station shifts. Its savings were highest despite the lowest endpoint health in seed 2026.")

    print("\n## Growth can hide years of decline")
    spells = [(p, s, *fall) for (p, s), row in new.items() for fall in row["north"]]
    complete = [e for e in spells if e[-1]]
    longest = max(complete, key=lambda e: date.fromisoformat(e[-1]) - date.fromisoformat(e[2]))
    policy, seed, start, peak, low, end = longest
    print(f"\nFrom year one, each admission and departure in the history was applied to the headcount and checked "
          f"at each later checkpoint. North fell below its previous peak {len(spells)} times and regained that headcount "
          f"{len(complete)} times. Railway had {sum(len(r['railway']) for r in new.values())} such declines. "
          f"At year 50, {sum(r['larger'] for r in new.values())} of 36 group histories ended above their year-one size. "
          "Repeated histories across policies count separately.")
    run = new[policy, seed]
    print(f"\nThe longest completed decline was North under {policy}, seed {seed}. Membership fell below "
          f"{peak} on {start}, reached {low} and recovered to {peak} on {end}. It ended at {run['other_size']}.")
    for event in run["events"]:
        if start <= event["Date"] <= end and NORTH in event["RelatedEntityIds"] and event["Type"] != "LeadershipSuccession":
            print(f"\n* {event['Date']} · {event['Description']}")
    print(f"\nNorth ended with {run['other_leader']} in charge. Railway finished with {run['own_size']} members "
          f"and {run['own_cash']} in the treasury, compared with {old[policy, seed]['own_size']} members and "
          f"{old[policy, seed]['own_cash']} previously. The same seed under passive play left North with "
          f"{new['passive', seed]['other_leader']} and {new['passive', seed]['other_size']} members. "
          "Restoring headcount does not establish restored trust. The two-group pilot leaves sustained decline, "
          "financial collapse and player engagement in larger worlds open.")
    print("\nReproduce with `python3 -B tools/qa/phase7_outcomes.py` from the repository root. "
          "The default inputs are `Local-TERRACE/phase7-verified` and `Local-TERRACE/p7-closure`. "
          "Each needs both seed folders, comparison CSVs, logs and compressed checkpoints.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--previous", type=Path, default=Path("Local-TERRACE/phase7-verified"))
    parser.add_argument("--current", type=Path, default=Path("Local-TERRACE/p7-closure"))
    args = parser.parse_args()
    report(read_series(args.previous), read_series(args.current))
