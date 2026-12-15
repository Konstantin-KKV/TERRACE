"""Audit cumulative evidence in the compressed slots produced by --career-horizon."""
from __future__ import annotations

import argparse
import csv
from datetime import date
from collections import Counter, defaultdict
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


def away_day_evidence(world, older, history, path):
    """Check commitments against independent attendance, activity and cash records."""
    days = world["PersonalCareer"].get("AwayDays") or []
    if days:
        require(world["FormatVersion"] >= 38, f"Unversioned away commitments at {path}")
    if older:
        previous = older["PersonalCareer"].get("AwayDays") or []
        require(len(previous) <= len(days), f"Lost personal itinerary at {path}")
        for old, new in zip(previous, days):
            for key, value in old.items():
                if old["Result"] is None and key in ("Result", "Outcome", "Wage"):
                    continue
                require(new[key] == value, f"Away decision or settlement changed at {path}")
    receipts = {p["Id"]: p for p in world["Transactions"] if p["Category"] == "Personal: Station shift"}
    study = [a["On"] for a in world["PersonalCareer"]["Activities"] if a["Kind"] == 2]
    stamps = {s["FixtureId"]: s for s in world["PassportStamps"] if s["CharacterId"] == PLAYER}
    passengers, waiting = defaultdict(list), defaultdict(list)
    for plan in world["MatchdayPlans"]:
        roster = plan["Outcome"]
        if roster:
            for key, index in (("AttendeeIds", passengers), ("LeftBehindIds", waiting)):
                index[plan["FixtureId"]].extend([plan["OrganizationId"]] * roster[key].count(PLAYER))
    paid = {t["FixtureId"]["Value"] for t in world["PersonalCareer"]["Trips"]}
    matches = {f["Id"]: f["Date"] for f in world["Fixtures"]}
    dates = set()
    outcomes = Counter()
    earnings = Decimal(0)
    for d in days:
        match = d["Fixture"]["Value"]
        when = d["Day"]
        require(match not in paid and when not in dates and matches[match] == when, f"Duplicate away day at {path}")
        dates.add(when)
        decision = d["Decision"]["Value"]
        source = history[decision]
        require(source["Date"] == d["ChosenOn"] < when and source["RelatedEntityIds"][:2] == [PLAYER, match]
                and source["RestrictedTo"] == [], f"Unlinked private commitment at {path}")
        result = d["Result"]
        require((result is None) == (when > world["CurrentDate"]), f"Unsettled or premature away day at {path}")
        if result is None:
            continue
        evidence = history[d["Outcome"]["Value"]]
        require(evidence["Date"] == when and evidence["RelatedEntityIds"][:3] == [PLAYER, match, decision]
                and evidence["RestrictedTo"] == [], f"Lost personal outcome at {path}")
        require((match in stamps) == (result == 0), f"Wrong attendance for {match} at {path}")
        group = d["Group"]["Value"] if d.get("Group") else None
        require(passengers[match] == ([group] if result == 0 else []), f"Unexpected passenger on {match} at {path}")
        if result == 7:  # An access refusal can occur before a booking or during allocation.
            require(waiting[match] in ([], [group]), f"Wrong access refusal on {match} at {path}")
        else:
            require(waiting[match] == ([group] if result == 2 else []), f"Unexpected waiting list on {match} at {path}")
        if result == 0:
            stamp = stamps[match]
            require(stamp["OrganizationId"] == d["Group"]["Value"] and stamp["HistoryId"] in evidence["RelatedEntityIds"],
                    f"Wrong group receipt at {path}")
        if result == 5:
            transfer = receipts.pop(d["Wage"])
            rate = 16 if sum(on < when for on in study) >= 3 else 10
            require(transfer["Amount"] == rate and transfer["Date"] == when and transfer["Destination"] == PLAYER
                    and d["Wage"] in evidence["RelatedEntityIds"], f"Wrong station pay at {path}")
            earnings += rate
        outcomes[result] += 1
    require(not receipts, f"Station shift paid without work at {path}")
    return dict(group_trips=outcomes[0], no_transport=outcomes[1], no_place=outcomes[2],
                work_conflicts=outcomes[3], health_conflicts=outcomes[4], station_shifts=outcomes[5],
                station_income=earnings, family_days=outcomes[6], no_access=outcomes[7])


def community_evidence(world, history, path):
    changes = set()
    responses = set()
    people = {c["Id"]: c for c in world["Characters"]}
    journeys = {p["Outcome"]["HistoryId"]: p for p in world["MatchdayPlans"] if p["Outcome"]}
    payments = {p["Id"]: p for p in world["Transactions"]}
    kinds = Counter()
    for event in world["CommunityEvents"]:
        scheduled = history[event["SchedulingHistoryId"]]
        kinds[event["Kind"]] += 1
        for key in scheduled["RelatedEntityIds"]:
            source = history.get(key, {})
            if source.get("Type") == "NpcAwayMemberLeft":
                group = event["OrganizationId"]
                refs = source["RelatedEntityIds"]
                host = scheduled["RelatedEntityIds"][-1]
                require(key not in responses and source["Date"] <= event["ScheduledOn"]
                        and event["Kind"] == 1 and group == refs[0] and source["RestrictedTo"] == [group]
                        and scheduled["RestrictedTo"] == [group] and host not in (refs[1], PLAYER)
                        and 3 in people[host]["Skills"] and people[host]["Name"] in scheduled["Description"],
                        f"Invalid volunteer or reused departure at {path}")
                seasons = set()
                for loss in refs[3:]:
                    evidence = history[loss]
                    members = evidence["RelatedEntityIds"]
                    plan = journeys[members[2]]
                    require(evidence["Type"] == "NpcAwaySeatShortage" and members[0] == plan["OrganizationId"] == group
                            and refs[1] in members[3:] and refs[1] in plan["Outcome"]["LeftBehindIds"]
                            and plan["Capacity"] == len(plan["Outcome"]["AttendeeIds"])
                            and payments[plan["TransactionId"]]["Amount"] == -plan["Cost"],
                            f"Missing paid seat shortage at {path}")
                    seasons.add(members[1])
                charge = payments[event["TransactionId"]]
                require(len(seasons) >= 3 and charge["Source"] == group and charge["Amount"] == -event["Cost"]
                        and charge["Date"] == event["ScheduledOn"], f"Unsupported community booking at {path}")
                responses.add(key)
            if source.get("Type") != "LeadershipSuccession":
                continue
            require(key not in changes and source["Date"] <= event["ScheduledOn"]
                    and event["OrganizationId"] in source["RelatedEntityIds"], f"Repeated or misattributed handover at {path}")
            changes.add(key)
    return dict(story_evenings=kinds[0], food_drives=kinds[1], tournaments=kinds[2], new_mandate_events=len(changes),
                responses_to_departure=len(responses))


def member_evidence(world, older, path):
    """These pilot policies start as Railway members at the undisrupted monthly rate."""
    career = world["PersonalCareer"]
    statements = career.get("Contributions") or []
    if older:
        previous = older["PersonalCareer"].get("Contributions") or []
        require(statements[:len(previous)] == previous, f"Earlier contribution rewritten at {path}")
    transfers = world["Transactions"]
    private = [t for t in transfers if t["Category"] == "Personal: Member contribution"]
    collective = {(t["Date"], t["Destination"]): t["Amount"] for t in transfers
                  if t["Category"] == "Membership dues" and t["Source"] == "Members"}
    dues, waived, debits = Decimal(0), 0, []
    if career.get("Opening") is not None:
        require(world["FormatVersion"] >= 39, f"Unversioned career terms at {path}")
    else:
        require(not statements, f"Unexpected private assessment on original contract at {path}")
    seen = set()
    for entry in statements:
        key = (entry["Day"], entry["Group"]["Value"])
        share, count = entry["Paid"], entry["Payers"]
        require(key not in seen and key[0].endswith("-01") and key[1] == OWN
                and 0 < count <= len(world["Characters"]) and share in (0, 10), f"Invalid share at {path}")
        require(collective.get(key, 0) == 10 * (count - 1) + share, f"Combined receipt disagrees at {path}")
        seen.add(key)
        if share:
            debits.append((key[0], PLAYER, "Members", -share))
        else:
            waived += 1
        dues += share
    require(debits == [(t["Date"], t["Source"], t["Destination"], t["Amount"]) for t in private],
            f"Missing or doubled member share at {path}")
    return dict(member_dues=dues, waived=waived, issues=len(world.get("FanzineIssues") or []),
                home_help=-sum(t["Amount"] for t in transfers if t["Category"] == "Personal: Home help"),
                changes_of_leader=sum(h["Type"] == "LeadershipSuccession" for h in world["History"]),
                seat_gifts=sum(h["Type"] == "NpcAwaySeatGiven" for h in world["History"]))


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
        row.update(away_day_evidence(world, older, history, path))
        row.update(community_evidence(world, history, path))
        row.update(member_evidence(world, older, path))
        row["sha256"] = hashlib.sha256(path.read_bytes()).hexdigest()
        yield row
        older = world


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folders", type=Path, nargs="+", help="Horizon outputs for the same seed")
    parser.add_argument("--years", type=int, choices=(1, 5, 10, 25, 50), default=50)
    args = parser.parse_args()
    checkpoints = [y for y in (5, 10, 25, 50) if y <= args.years]
    seen = set()
    rows = []
    for folder in args.folders:
        # Legacy directories begin at year five. A new series also audits the first year's prefix.
        earliest = 1 if any(folder.glob("*-1.json")) else 5
        starts = sorted(folder.glob(f"*-{earliest}.json"))
        require(starts, f"No first checkpoint at {folder}")
        for path in starts:
            policy = path.stem[:-2]
            require(policy not in seen, f"Duplicate policy {policy}")
            seen.add(policy)
            if earliest == 5:
                require(args.years >= 5, f"No first year at {folder}")
            horizons = ([1] if earliest == 1 else []) + checkpoints
            rows.extend(verify_slots([folder / f"{policy}-{y}.json" for y in horizons]))
    writer = csv.DictWriter(sys.stdout, fieldnames=rows[0].keys(), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)


if __name__ == "__main__":
    main()
