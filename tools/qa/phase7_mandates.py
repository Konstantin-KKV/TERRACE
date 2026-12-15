#!/usr/bin/env python3
"""Verify the Phase 7 career, mandate control and density series without changing evidence."""
import argparse
import csv
import gzip
import hashlib
import json
import re
from collections import Counter
from decimal import Decimal
from itertools import product
from pathlib import Path

from check_career_continuity import verify_slots
from phase7_event_counts import PROJECT, ROUTINE, audit
from phase7_outcomes import NORTH, POLICIES, SEEDS, YEARS, read_series, require

CONTROLS = ("standard", "reserve90", "no-charity", "extra-founder", "challenge", "endorsed", "unfunded")
DENSITIES = ((2, 200), (10, 10), (50, 10), (200, 10))
MANDATES = ("NpcAwayMemberLeft", "NpcTravelBallot", "NpcRenewalBallot", "NpcTravelPledgeKept",
            "NpcTravelPledgeMissed", "NpcCommunityHostTrained")


def load_pair(base, suffix, seed, year, digest=None):
    raw = Path(f"{base}.json.gz").read_bytes()
    require(raw == Path(f"{base}-{suffix}.json.gz").read_bytes(), f"Replay mismatch at {base}")
    if digest is not None:
        require(hashlib.sha256(raw).hexdigest() == digest.lower(), f"Digest mismatch at {base}")
    world = json.loads(gzip.decompress(raw), parse_float=Decimal)
    require(world["RandomSeed"] == seed and world["CurrentDate"] == f"{year}-07-01", base)
    return world


def check_fields(row, expected, base):
    for key, value in expected.items():
        actual = Decimal(row[key]) if isinstance(value, (int, Decimal)) else row[key]
        require(actual == value, f"{base} {key} reported {actual}, found {value}")


def current_members(group):
    # OrganizationContrast and ScaleSeasons include candidates and inactive members.
    return sum(0 <= status <= 6 for status in group["Members"].values())


def controls(root):
    pending = set(product(SEEDS, CONTROLS, (2, 10)))
    with (root / "contrast.csv").open(newline="", encoding="utf-8") as file:
        rows = list(csv.DictReader(file))
    for row in rows:
        key = seed, scenario, year = int(row["seed"]), row["control"], int(row["year"])
        require(key in pending, f"Unexpected or duplicate control {key}")
        pending.remove(key)
        base = root / "scenarios" / f"{seed}-{scenario}-{year}"
        world = load_pair(base, "repeat", seed, 2026 + year)
        north, = [g for g in world["Organizations"] if g["Id"] == NORTH]
        names = {p["Id"]: p["Name"] for p in world["Characters"]}
        balance = sum(t["Amount"] for t in world["Transactions"] if NORTH in (t["Source"], t["Destination"]))
        require(north["Cash"] >= 0 and world["SelectedOrganizationId"] != NORTH, base)
        deployed = [p["Outcome"] for p in world["MatchdayPlans"] if p["OrganizationId"] == NORTH and p["Outcome"]]
        offers = [e for e in world["TriggeredEvents"] if e["OrganizationId"] == NORTH and e["DefinitionId"] == PROJECT]
        require(len(offers) <= 1, base)
        offer = offers[0] if offers else {}
        meetings = Counter(e["Kind"] for e in world["CommunityEvents"] if e["OrganizationId"] == NORTH
                           and e["Outcome"] and e["Outcome"]["Result"] == 1)
        history = Counter(h["Type"] for h in world["History"] if NORTH in h["RelatedEntityIds"])
        check_fields(row, dict(opening=north["Cash"] - balance, cash=north["Cash"], members=current_members(north),
                               office=names.get(north["LeaderId"], "vacant"), confidence=north["LeadershipConfidence"],
                               trips=len(deployed), attendance=sum(len(t["AttendeeIds"]) for t in deployed),
                               project_date=offer.get("TriggeredOn", ""), project=offer.get("SelectedChoiceId") or "",
                               stories=meetings[0], drives=meetings[1], cups=meetings[2],
                               crises=history["LeadershipCrisisDetected"], admissions=history["CandidateAdmitted"]), base)
    require(not pending, f"Missing controls {pending}")
    print(f"Verified {len(rows)} controls and {2 * len(rows)} matching saves.")


def scale(root):
    count = 0
    for seed in SEEDS:
        folder = root / f"scale{seed}"
        lines = folder.with_suffix(".log").read_text(encoding="utf-8").splitlines()
        require(f"| seed {seed} |" in lines[0] and lines[-1] == "SCALE SEASONS PASS", folder)
        pending = set(product(DENSITIES, (2027, 2028)))
        for row in csv.DictReader(lines[1:-1]):
            groups, roster, year = (int(row[k]) for k in ("groups", "roster", "year"))
            key = ((groups, roster), year)
            require(key in pending, f"Unexpected or duplicate density {key}")
            pending.remove(key)
            base = folder / f"g{groups}-r{roster}-{year}"
            world = load_pair(base, "replay", seed, year, row["replay_sha256"])
            history = Counter(e["Type"] for e in world["History"])
            teams = world["Organizations"]
            check_fields(row, dict(groups=len(teams), people=len(world["Characters"]), history=len(world["History"]),
                                   members=sum(map(current_members, teams)), cash=sum(t["Cash"] for t in teams),
                                   admitted=history["CandidateAdmitted"], exits=history["NpcAwayMemberLeft"],
                                   plans=sum(p["Outcome"] is not None for p in world["MatchdayPlans"]),
                                   stamps=len(world["PassportStamps"]), save_bytes=base.with_suffix(".json.gz").stat().st_size), base)
            count += 1
        require(not pending, f"Missing densities {pending}")
    print(f"Verified {count} density checkpoints and {2 * count} save digests.")


def careers(root):
    series = read_series(root)  # Hashes against the run log and index, ledgers and roster history.
    print("seed policy savings health family attended leadership_changes Railway North North_organizers", *MANDATES)
    totals, kinds = Counter(), Counter()
    for seed in SEEDS:
        folder = root / f"seed{seed}"
        with (folder / "comparison.csv").open(encoding="utf-8", newline="") as file:
            index = {(r["policy"], int(r["years"])): r for r in csv.DictReader(file)}
        for policy in POLICIES:
            paths = [folder / policy / f"{policy}-{year}.json" for year in YEARS]
            facts = list(verify_slots(paths))
            require(len(facts) == len(YEARS), policy)
            for path, year, record in zip(paths, YEARS, facts):
                require(index[policy, year] == {k: "" if v is None else str(v) for k, v in record.items()}, path)
                log = f"seed{seed}-{path.stem}.log"
                lines = [(root / run / log).read_text(encoding="utf-8").splitlines()[-1]
                         for run in ("final-load", "confirmed-load")]
                require(lines[0] == lines[1] and re.fullmatch(
                    rf"SAVE REPLAY PASS {2026 + year}-07-02 [0-9A-Fa-f]{{64}}", lines[0]), log)
            row = series[policy, seed]
            counts = audit(paths[-1], seed, False)
            totals.update(counts)
            with gzip.open(paths[-1], "rt", encoding="utf-8-sig") as file:
                world = json.load(file)
            group, = [g for g in world["Organizations"] if g["Id"] == NORTH]
            kinds.update(e["DefinitionId"] for e in world["TriggeredEvents"])
            print(seed, policy, *(row[k] for k in ("savings", "health", "family", "attended", "changes_of_leader",
                                                   "own_size", "other_size")), list(group["Members"].values()).count(4),
                  *(counts[k] for k in MANDATES))
    print(f"Verified {len(series) * len(YEARS)} checkpoints and paired next-day digests.")
    print("Organizations larger than year one", sum(r["larger"] for r in series.values()), "of", 2 * len(series))
    print("Decline spells", *(f"{g}={sum(len(r[g]) for r in series.values())}" for g in ("north", "railway")))
    print("Event triggers", totals["triggers"], *(f"{k}={v}" for k, v in sorted(kinds.items())))
    print("Routine", sum(totals[k] for k in ROUTINE), "same-roster repeat answers", totals["repeat"],
          "campaigns with a new non-leadership event type after year 25", totals["late"])
    fields = (*MANDATES, "NpcAwaySeatGiven", "NpcAwaySeatKept", "LeadershipSuccession", "CandidateAdmitted",
              "ArchiveSkillPassed", "stories", "cups", "drives", "short")
    print("Career totals", *(f"{k}={totals[k]}" for k in fields))


def runtime(root):
    """Check independent route logs and exported save pairs, including the negative controls."""
    def read(name):
        text = (root / name).read_text(encoding="utf-8")
        require(not re.search(r"ERROR:|Unhandled exception|Missing interface key:", text), name)
        return text

    managed = re.findall(r"Failed:\s+0, Passed:\s+(\d+), Skipped:\s+0,", read("managed.log"))
    require(len(managed) == 2 and sum(map(int, managed)) >= 714, "Incomplete managed tests")
    tasks = json.loads(read("full-suite/tasks.json"))
    passed = read("full-suite.log").splitlines()
    require(len(tasks) == len(passed) == len(set(passed)) == 129, "Incomplete native route list")
    for route, marker, filename, _ in tasks:
        require("PASS " + filename in passed and marker in read("full-suite/" + filename), route)
    for name in ("priority-start priority-home priority-travel priority-rent learner-en learner-ru "
                 "tradition-en tradition-ru annual-minutes").split():
        require("PASS" in read("live-extra/" + name + ".log"), name)
    require("Live pilot checks passed." in read("extra.log"), "Live pilot")
    for locale in ("ru", "en"):
        for route, marker, proof in (
            ("ballot", "MANDATE", "2035 trained host, observer privacy, unchanged ledger"),
            ("family", "SUNDAYS", "hours=13 support=60 household+visits=128"),
            ("readers", "READERS", "signed reply, actual readers, private history, archive after reload"),
        ):
            log = read(f"native/{route}-{locale}/run.log")
            require(f"GODOT {marker} PASS {locale.upper()}" in log and proof in log, (route, locale))
        require("hours=13 support=60 household+visits=128" in read(f"modern-family/{locale}/run.log"),
                "Family visits on the new endpoint")
    stand = read("native/stand-ru/run.log")
    require("GODOT GRIP STUDY PASS 96/97/200/1008" in stand and "TERRACE DISPLAY CHAIN PASS" in stand
            and "2 holders" in stand and "08-lot-reloaded" in stand, "Stand evidence")
    require("Full save after independent checkpoint replay · identical" in read("pyramid.log"), "Pyramid")
    for action in ("SAVE", "RELOAD"):
        require(read("app-test.log").count(f"EXPORTED {action} PASS") == 2, action)
    require("Verified macOS package" in read("package.log"), "Extracted app")
    for seed, policy, horizon in product(SEEDS, POLICIES, YEARS):
        slot = f"compatible-load/seed{seed}-{policy}-{horizon}.log"
        digest = read(slot).splitlines()[-1]
        require(re.fullmatch(rf"SAVE REPLAY PASS {2026+horizon}-07-02 [0-9A-Fa-f]{{64}}", digest), slot)
        require(digest == read(f"prior-load/seed{seed}-{policy}-{horizon}.log").splitlines()[-1], slot)
    print(f"Verified {sum(map(int, managed))} managed tests, 129 standalone routes, nine prepared routes, "
          "nine windowed sequences, two exported save pairs and 90 older saves.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("--runtime", action="store_true", help="Also verify the extracted runtime logs")
    args = parser.parse_args()
    evidence = args.root
    if args.runtime:
        runtime(evidence)
    controls(evidence)
    scale(evidence)
    careers(evidence)
    print("PHASE 7 MANDATES PASS")
