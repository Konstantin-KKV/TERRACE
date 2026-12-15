"""Audit cumulative evidence in the compressed slots produced by --career-horizon."""
from __future__ import annotations

import argparse
import csv
from datetime import date
from collections import Counter
from decimal import Decimal
import gzip
import hashlib
import json
from pathlib import Path
import sys

# These are the pilot organizations and the actor chosen by CareerHorizon.
PLAYER = "30000000-0000-0000-0000-000000000004"
OWN = "20000000-0000-0000-0000-000000000002"
NPC = "20000000-0000-0000-0000-000000000001"
ACTIVE_MEMBERS = {1, 2, 3, 4, 5}  # NewMember through Veteran
COUNCIL_BALLOT = 4
SHARE_HISTORY = 14


def require(ok, message):
    if not ok:
        raise ValueError(message)


def verified_stories(world, path):
    claims = [c for c in world["PersonalCareer"]["Commitments"] if c["Kind"] == SHARE_HISTORY]
    sc = [e for e in world["History"] if e["Type"] == "VeteranStoryShared"]
    require(len(sc) == len(claims), f"Detached veteran stories at {path}")
    if not claims:
        return 0
    require(world["FormatVersion"] >= 37, f"Missing lesson format at {path}")
    plans = {p["Id"]: p for p in world["MatchdayPlans"]}
    payments = {p["Id"]: p for p in world["Transactions"]}
    skills = {c["Id"]: c["Skills"] for c in world["Characters"]}
    prior, recipients = set(), set()
    for c in claims:
        match, learner = c["Subject"], c["Counterpart"]["Value"]
        require(match not in prior and learner not in recipients, f"Repeated history lesson at {path}")
        prior.add(match)
        recipients.add(learner)
        records = [e for e in sc if e["RelatedEntityIds"][:4] == [PLAYER, learner, OWN, match]]
        require(len(records) == 1 and c["Hours"] == 2 and records[0]["Date"] == c["On"],
                f"Unlinked history lesson at {path}")
        _, _, _, _, old_id, old_visit, new_id, new_visit = records[0]["RelatedEntityIds"]
        old, recent = plans[old_id], plans[new_id]
        for plan, event in ((old, old_visit), (recent, new_visit)):
            debit = payments[plan["TransactionId"]]
            outcome = plan["Outcome"]
            require(plan["OrganizationId"] == debit["Source"] == OWN and debit["Amount"] == -plan["Cost"] < 0
                    and outcome["HistoryId"] == event and PLAYER in outcome["AttendeeIds"],
                    f"Unpaid or absent veteran at {path}")
        then = date.fromisoformat(old["Outcome"]["ResolvedOn"])
        now = date.fromisoformat(c["On"])
        require((now.year - 5, now.month, now.day) >= (then.year, then.month, then.day)
                and old["FixtureId"] == match and old["Outcome"]["ResolvedOn"] < recent["Outcome"]["ResolvedOn"] <= c["On"]
                and learner not in old["Outcome"]["AttendeeIds"] and learner in recent["Outcome"]["AttendeeIds"]
                and old["Venue"] in (0, 1) and old["Venue"] in skills[learner],
                f"Missing historical basis or skill at {path}")
    return len(claims)


def verify_slots(paths):
    """Only compare checkpoints in one run of one policy. Do not repair supplied saves."""
    older = None
    route = paths[0].stem.rsplit("-", 1)[0]
    for path in paths:
        prefix, year = path.stem.rsplit("-", 1)
        require(prefix == route, f"Mixed policies at {path}")
        with gzip.open(path, "rt", encoding="utf-8-sig") as stream:
            world = json.load(stream, parse_float=Decimal)
        career = world["PersonalCareer"]
        require(career["CharacterId"]["Value"] == PLAYER, f"Unexpected actor at {path}")
        require(world["CurrentDate"] == f"{2026 + int(year)}-07-01", f"Wrong checkpoint at {path}")

        history = {e["Id"]: e for e in world["History"]}
        require(len(history) == len(world["History"]), f"Reused historical ID at {path}")
        for note in world["Memories"]:
            require(note["HistoricalEventId"] in history, f"Lost memory source at {path}")
        for claim in career["Commitments"]:
            require(claim["RecordId"]["Value"] in history, f"Lost personal decision at {path}")
        receipts = world["Transactions"]
        require(len({t["Id"] for t in receipts}) == len(receipts), f"Duplicate payment at {path}")
        balance = Decimal(0)
        for t in receipts:
            if PLAYER not in (t["Source"], t["Destination"]):
                continue
            require(t["Category"].startswith("Personal: "), f"Group charge on personal account at {path}")
            balance += t["Amount"]
            require(balance >= 0, f"Negative personal funds at {path} on {t['Date']}")
        if older:
            for field in ("History", "Transactions", "Memories", "PassportStamps"):
                old = older[field]
                require(old == world[field][:len(old)], f"Historical {field} changed before {path}")
            old = older["PersonalCareer"]["Commitments"]
            require(old == career["Commitments"][:len(old)], f"Personal decisions changed before {path}")
            previous = {c["Id"]: (c["Name"], c["BirthDate"]) for c in older["Characters"]}
            present = {c["Id"]: (c["Name"], c["BirthDate"]) for c in world["Characters"]}
            require(previous.items() <= present.items(), f"Identity drift before {path}")

        groups = {g["Id"]: g for g in world["Organizations"]}
        votes = Counter(d["Subject"] for d in (career.get("Duties") or []) if d["Kind"] == COUNCIL_BALLOT)
        require(max(votes.values(), default=0) <= 3, f"Recurring deadlock in new career at {path}")
        people = {c["Id"]: c["Name"] for c in world["Characters"]}
        row = dict(policy=route, years=int(year), date=world["CurrentDate"], format=world["FormatVersion"],
                   savings=balance, health=career["Health"], family=career["FamilySupport"],
                   contacts=len({c["Counterpart"]["Value"] for c in career["Commitments"] if c.get("Counterpart")}),
                   attended=sum(s["CharacterId"] == PLAYER for s in world["PassportStamps"]),
                   max_votes_per_question=max(votes.values(), default=0),
                   reviewed=sum(h["Type"] == "MatchdayDebrief" for h in world["History"]),
                   stories=verified_stories(world, path),
                   historical_records=len(history), memories=len(world["Memories"]))
        for key, group_id in (("own", OWN), ("other", NPC)):
            group = groups[group_id]
            row[key + "_size"] = sum(s in ACTIVE_MEMBERS for s in group["Members"].values())
            row[key + "_leader"] = people.get(group["LeaderId"], "")
            row[key + "_cash"] = group["Cash"]
        row["sha256"] = hashlib.sha256(path.read_bytes()).hexdigest()
        yield row
        older = world


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folders", type=Path, nargs="+", help="Horizon outputs for the same seed")
    parser.add_argument("--years", type=int, choices=(5, 10, 25, 50), default=50)
    args = parser.parse_args()
    checkpoints = [y for y in (5, 10, 25, 50) if y <= args.years]
    seen = set()
    rows = []
    for folder in args.folders:
        starts = sorted(folder.glob("*-5.json"))
        require(starts, f"No first checkpoint at {folder}")
        for path in starts:
            policy = path.stem[:-2]
            require(policy not in seen, f"Duplicate policy {policy}")
            seen.add(policy)
            rows.extend(verify_slots([folder / f"{policy}-{y}.json" for y in checkpoints]))
    writer = csv.DictWriter(sys.stdout, fieldnames=rows[0].keys(), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)


if __name__ == "__main__":
    main()
