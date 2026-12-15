"""Audit the two deterministic campaign trees and write the comparison CSV.

Run from the checkout with python3 -B tools/qa/phase71_results.py Local-TERRACE/p71.
The final tree takes priority when present. --after selects an earlier candidate.
Uses only saved records, the matching harness logs and the two pilot starts.
"""
import argparse
import csv
import gzip
import hashlib
import json
import re
import sys
from collections import Counter
from decimal import Decimal
from pathlib import Path

from phase71_campaigns import GROUP, PERSONAL, SEEDS, YEARS


STAGES = {"OrganizationDeclineRecorded": "Declining", "OrganizationDeclineLifted": "Operating",
          "OrganizationDissolved": "Dissolved", "OrganizationRevived": "Operating"}
COSTS = {"Away travel": "away", "Matchday preparation": "home", "Organization operations": "operations",
         "Headquarters": "premises", "Choreography": "choreography", "Fanzine printing": "publication",
         "Community event": "community", "Merchandise": "merchandise", "Anniversary print": "anniversary"}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def balance(data, org, opening):
    """Treat restricted movements as a second account, including their spending."""
    owner = org["Id"]
    restricted = {m["TransactionId"]: m for fund in data.get("RestrictedFunds", [])
                  if fund["HolderId"] == owner for m in fund["Movements"]}
    cash, minimum, maximum = opening, opening, opening
    income = spending = earmarked = donations = project_debits = 0
    regular = Counter()
    personal = Counter()
    actor = data.get("PersonalCareer", {}).get("CharacterId", {}).get("Value")
    entries = set()
    for entry in data["Transactions"]:
        key, value, category = entry["Id"], entry["Amount"], entry["Category"]
        require(key not in entries, f"duplicate payment {key}")
        entries.add(key)
        accounts = (entry["Source"], entry["Destination"])
        if actor and actor in accounts:
            personal[category] += value
            personal["credits" if value > 0 else "debits"] += value
        if key in restricted:
            move = restricted[key]
            require(move["Amount"] == abs(value) and entry["Date"] == move["On"] and owner in accounts,
                    f"mismatched restricted payment {key}")
            earmarked += value
            donations += max(0, value)
            project_debits += max(0, -value)
            require(earmarked >= 0, f"negative restricted balance on {key}")
        elif owner in accounts:
            cash += value
            minimum, maximum = min(minimum, cash), max(maximum, cash)
            regular[category] += value
            income += max(0, value)
            spending += max(0, -value)
    require(set(restricted) <= entries, "missing restricted payment")
    require(minimum >= 0 and cash == org["Cash"] == opening + income - spending, f"ledger mismatch {cash}")
    costs = {field + "_spent": -regular[category] for category, field in COSTS.items()}
    row = dict(opening=opening, cash=cash, cash_low=minimum, cash_high=maximum,
               receipts=income, dues=regular["Membership dues"], other_receipts=income-regular["Membership dues"],
               spending=spending, **costs, other_spent=spending-sum(costs.values()),
               restricted_in=donations, restricted_out=project_debits, restricted_left=earmarked)
    if actor:
        row.update(personal_open=personal["Personal: Starting savings"],
                   personal_income=personal["credits"]-personal["Personal: Starting savings"],
                   personal_spent=-personal["debits"], personal_cash=personal["credits"]+personal["debits"],
                   wages=personal["Personal: Weekly pay"], essentials=-personal["Personal: Household essentials"],
                   home_help=-personal["Personal: Home help"], family_spent=-personal["Personal: Spend time with family"],
                   tickets_spent=-sum(v for k, v in personal.items() if k.endswith(" ticket")))
        row["personal_other_spent"] = row["personal_spent"] - sum(row[k] for k in (
            "essentials", "home_help", "family_spent", "tickets_spent"))
    return row


def indicators(data, policy):
    me = data["SelectedOrganizationId"]
    org = next(o for o in data["Organizations"] if o["Id"] == me)
    personal = policy in PERSONAL
    require(bool(data.get("PersonalCareer")) == personal, "unexpected career mode")
    require(org["Name"] == ("Railway Terrace Group" if personal else "North Stand Collective"), "wrong pilot start")
    row = dict(organization=org["Name"], **balance(data, org, 620 if personal else 1000))
    other, = (o for o in data["Organizations"] if o["Id"] != me)
    control = balance(data, other, 1000 if personal else 620)
    row.update(other_org_cash=control["cash"], other_org_active=sum(1 <= r <= 5 for r in other["Members"].values()))
    roles = list(org["Members"].values())
    require(all(role in range(9) for role in roles), "unrecognised membership status")
    history = [h for h in data["History"] if me in h["RelatedEntityIds"]]
    records = Counter(h["Type"] for h in history)
    stage = next((STAGES[h["Type"]] for h in reversed(history)
                  if h["Type"] in STAGES and h["RelatedEntityIds"][0] == me), "Operating")
    roster = sum(1 <= role <= 5 for role in roles)
    eligible = sum(2 <= role <= 4 for role in roles)
    row.update(stage=stage, dissolved=records["OrganizationDissolved"], revived=records["OrganizationRevived"],
               registered=sum(r <= 6 for r in roles), active_roster=roster, core=sum(r in (3, 4) for r in roles),
               dues_roles=eligible, inactive=roles.count(6), former=sum(r >= 7 for r in roles),
               admissions=records["CandidateAdmitted"], status_changes=records["MembershipChanged"],
               exits=sum(h["Type"] == "MembershipChanged" and
                         bool(re.search(r" to (FormerMember|ExpelledMember) in ", h["Description"])) for h in history),
               office_filled=int(bool(org.get("LeaderId"))), successions=records["LeadershipSuccession"],
               vacancies=records["LeadershipVacated"], confidence=org["LeadershipConfidence"],
               dues_payments=records["MembershipIncome"], dues_pauses=records["MembershipDuesPaused"],
               dues_resumptions=records["MembershipDuesResumed"], rent_payments=records["HeadquartersRentPaid"],
               reserve_months=round(row["cash"] / (10*eligible), 2) if eligible else "")
    events = [e for e in data["TriggeredEvents"] if e["OrganizationId"] == me]
    decisions = {(e["DefinitionId"], e["SelectedChoiceId"]) for e in events if e.get("SelectedChoiceId")}
    service = [e for e in events if e["DefinitionId"] == "group-service-v1"]
    options = Counter(e.get("SelectedChoiceId") for e in service)
    receipts = {t["Id"]: t for t in data["Transactions"]
                if t["Source"] == me and t["Category"] == "Anniversary print"}
    printed = [h for h in history if h["Type"] == "ServicePrinted"]
    require(len(service) == records["ServiceMilestone"]
            and options["pass-the-work"] == records["ServiceTaught"]
            and options["anniversary-print"] == len(printed) == len(receipts)
            and {h["RelatedEntityIds"][-1] for h in printed} == set(receipts)
            and all(t["Amount"] == -45 for t in receipts.values()),
            f"service decision or anniversary payment mismatch for {policy}")
    row.update(service_invitations=len(service), service_prints=len(printed), service_teach=options["pass-the-work"],
               service_decline=options["leave-in-records"], service_unselected=options[None])
    plans = [p for p in data["MatchdayPlans"] if p["OrganizationId"] == me and p.get("Outcome")]
    outcomes = [p["Outcome"] for p in plans]
    attendees = [a for p in outcomes for a in p["AttendeeIds"]]
    stamps = [s for s in data["PassportStamps"] if s["OrganizationId"] == me]
    issues = [i for i in data.get("FanzineIssues", []) if i["OrganizationId"]["Value"] == me]
    require(len(issues) == records["FanzinePublished"], f"issue archive disagrees with ledger for {policy}")
    shows = [c["Outcome"]["Result"] for c in data["Choreographies"]
             if c["OrganizationId"] == me and c.get("Outcome")]
    projects = [e["Outcome"]["Result"] for e in data["CommunityEvents"]
                if e["OrganizationId"] == me and e.get("Outcome")]
    last_year = int(data["CurrentDate"][:4])
    last_five = f"{last_year-5}-07-01"
    row["recent_service"] = sum(e["TriggeredOn"] > last_five for e in service)
    row.update(events=len(events), event_kinds=len({e["DefinitionId"] for e in events}), distinct_choices=len(decisions),
               resolved=sum(bool(e.get("SelectedChoiceId")) for e in events),
               recent_events=sum(e["TriggeredOn"] > last_five for e in events),
               recent_kinds=len({e["DefinitionId"] for e in events if e["TriggeredOn"] > last_five}),
               matches=len(plans), away_matches=sum(p["Venue"] == 1 for p in plans),
               attendance=len(attendees), unique_attendees=len(set(attendees)),
               recent_attendance=sum(len(p["AttendeeIds"]) for p in outcomes if p["ResolvedOn"] > last_five),
               left_behind=sum(len(p["LeftBehindIds"]) for p in outcomes), stamps=len(stamps),
               community_outcomes=records["CommunityEventResolved"], traditions=records["CommunityTraditionEstablished"],
               projects_completed=projects.count(1), publications=len(issues),
               copies=sum(i["Copies"] for i in issues), handouts=sum(bool(i.get("Handout")) for i in issues),
               display_outcomes=len(shows), displays_complete=shows.count(2), displays_partial=shows.count(1),
               collectibles=sum(c["OwnerId"] == me for c in data["Collectibles"]),
               history=len(history), history_types=len(records), world_history=len(data["History"]),
               regional_crises=len(data.get("EconomicCrises", [])))
    if personal:
        career = data["PersonalCareer"]
        actor = career["CharacterId"]["Value"]
        row.update(reputation=career["Reputation"], health=career["Health"], family=career["FamilySupport"],
                   personal_leader=int(org.get("LeaderId") == actor),
                   personal_stamps=sum(s["CharacterId"] == actor for s in data["PassportStamps"]))
    require(len(stamps) == len(attendees), "group stamp count and matchday attendance differ")
    return row


def trajectory(root, version, seed, policy):
    directory = root / f"seed{seed}"
    log = (directory / (policy+".log")).read_text()
    elapsed = Decimal((directory / (policy+".seconds")).read_text().strip())
    personal = policy in PERSONAL
    require(("CAREER" if personal else "GROUP")+" HORIZON PASS" in log, f"failed run {policy}")
    short_weeks = unmet = 0
    for year in YEARS:
        path = directory / policy / f"{policy}-{year}.json"
        raw = path.read_bytes()
        digest = hashlib.sha256(raw).hexdigest()
        if year == YEARS[-1]:
            require(raw == (path.parent / "reload.json").read_bytes(), f"final reload mismatch {path}")
        data = json.loads(gzip.decompress(raw), parse_float=Decimal)
        date = f"{2026+year}-07-01"
        require(data["RandomSeed"] == seed and data["CurrentDate"] == date, f"wrong campaign at {path}")
        metrics = indicators(data, policy)
        del data
        checkpoint = ""
        if personal:
            segment = "\n".join(line for line in log.splitlines() if re.match(fr"{policy} Y\d+-{year} \|", line))
            require(f"reload=identical bytes={len(raw)} sha256={digest}" in segment, f"save mismatch {path}")
            savings = re.search(r"savings=([\d.]+)", segment)
            require(savings and Decimal(savings[1]) == metrics["personal_cash"], f"personal ledger mismatch {path}")
            distress = re.search(r"shortWeeks=(\d+) unmet=([\d.]+)", segment)
            require(distress, f"missing household costs {path}")
            short_weeks += int(distress[1])
            unmet += Decimal(distress[2])
            metrics.update(short_weeks=short_weeks, unmet=unmet)
        else:
            record = re.search(fr"^{policy} {year} {date} cash=([\d.]+) members=(\d+) stage=(\w+) elapsed=(\d+) sha256=(\w+)$",
                               log, re.MULTILINE)
            require(record and record[5].lower() == digest and Decimal(record[1]) == metrics["cash"]
                    and int(record[2]) == metrics["registered"] and record[3] == metrics["stage"], f"log mismatch {path}")
            checkpoint = int(record[4])
        yield dict(version=version, seed=seed, mode="personal" if personal else "group", policy=policy, year=year,
                   **metrics, save_bytes=len(raw), checkpoint_ms=checkpoint,
                   total_seconds=elapsed if year == 50 else "", sha256=digest)


def verify_jobs(root):
    """The producer writes the log beside the candidate tree, one line per completed campaign."""
    jobs = root.with_name(root.name + ".log").read_text().splitlines()
    expected = {(seed, policy) for seed in SEEDS for policy in GROUP + PERSONAL}
    pairs = set()
    for line in jobs:
        seed, policy, status, seconds = line.split()
        require(status == "0" and Decimal(seconds) > 0, f"unsuccessful job {line}")
        pairs.add((int(seed), policy))
    require(pairs == expected and len(jobs) == len(expected), f"incomplete job matrix in {root}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, nargs="?", help="parent of baseline/ and final/ or after/")
    parser.add_argument("--baseline", type=Path, help="override baseline root containing seed99/ and seed2026/")
    choice = parser.add_mutually_exclusive_group()
    choice.add_argument("--after", type=Path, help="select an earlier or alternate candidate without a batch log")
    choice.add_argument("--final", type=Path, help="use a final candidate with a complete sibling .log")
    parser.add_argument("--csv", type=Path, help="destination file or - for stdout")
    args = parser.parse_args()
    if not args.folder and not (args.baseline and (args.after or args.final)):
        parser.error("Supply a root folder or --baseline with --after or --final.")
    targets = {"baseline": args.baseline or args.folder / "baseline"}
    if args.final or (not args.after and (args.folder / "final").is_dir()):
        targets["final"] = args.final or args.folder / "final"
        verify_jobs(targets["final"])
    else:
        targets["after"] = args.after or args.folder / "after"
    destination = args.csv or Path("docs/production/PHASE_71_BALANCE.csv")
    rows = []
    for version, root in targets.items():
        for policy in GROUP + PERSONAL:
            for seed in SEEDS:
                rows.extend(trajectory(root, version, seed, policy))
            print(version, policy, "verified", file=sys.stderr, flush=True)

    def write(stream):
        writer = csv.DictWriter(stream, fieldnames=list(dict.fromkeys(k for row in rows for k in row)), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)

    if destination == Path("-"):
        write(sys.stdout)
    else:
        with destination.open("w", newline="", encoding="utf-8") as stream:
            write(stream)
    print(f"{len(rows)} reconciled checkpoints saved to {destination}", file=sys.stderr)


if __name__ == "__main__":
    main()
