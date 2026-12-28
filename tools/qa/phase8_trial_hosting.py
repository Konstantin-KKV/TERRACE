"""Audit actual payments, return visits and missed places in paired council saves."""
import argparse
import csv
import gzip
import json
from collections import Counter
from datetime import date
from hashlib import sha256
from pathlib import Path


def check(ok, *info):
    if not ok:
        raise ValueError(info)


def audit(build, path, seed, role, year):
    name = path / f"seed{seed}" / role
    source = name / f"{role}-{year}.json"
    digest = sha256(source.read_bytes()).hexdigest()
    log = name.with_suffix(".log").read_text()
    check(digest.upper() in log and "GROUP HORIZON PASS" in log, source)
    with gzip.open(source) as stream:
        save = json.load(stream)
    owner = save["SelectedOrganizationId"]
    team = next(g for g in save["Organizations"] if g["Id"] == owner)
    active = sum(1 <= m <= 5 for m in team["Members"].values())
    entries = {h["Id"]: h for h in save["History"]}
    records = Counter(h["Type"] for h in entries.values() if h["RelatedEntityIds"][:1] == [owner])
    visits = {p["Outcome"]["HistoryId"]: p for p in save["MatchdayPlans"] if p["OrganizationId"] == owner
              and p.get("Outcome") and not p.get("Cancellation") and p["Cost"] > 0}
    seasons = {s["Id"]: s for s in save["Seasons"]}
    payments = {t["Id"]: t for t in save["Transactions"]}
    for trip in visits.values():
        charge = payments[trip["TransactionId"]]
        check(charge["Source"] == owner and charge["Amount"] == -trip["Cost"], source, "cost")
    bids = [b for b in save["MembershipCandidacies"] if b["OrganizationId"] == owner]
    trials = [b for b in bids if b["AdmittedBy"] == 1 and b["NominatedOn"] >= "2027-01-01"]
    homes = set()
    claims = gap = days = 0
    for b in trials:
        day = b["ResolvedOn"]
        days += (date.fromisoformat(day) - date.fromisoformat(b["NominatedOn"])).days
        if build == "before":
            gap += int(not any(p["Outcome"]["ResolvedOn"] == day for p in visits.values()))
            continue
        admission = entries[b["ResolutionHistoryId"]]
        refs = admission["RelatedEntityIds"]
        check(refs[:3] == [b["Id"], owner, b["CharacterId"]] and len(refs) >= 6 and
              (len(refs)-6) % 4 == 0 and admission["Date"] == day, source, "minute")
        home = visits[refs[4]]
        end = seasons[refs[5]]
        check(home["Venue"] == 0 and home["FixtureId"] == refs[3] and refs[3] not in homes and
              home["Outcome"]["AttendeeIds"] and end["CompletedOn"] <= b["NominatedOn"] <
              home["Outcome"]["ResolvedOn"] <= day, source, "home")
        homes.add(refs[3])
        people = set()
        for i in range(6, len(refs), 4):
            person, first, second, paid = refs[i:i+4]
            check(first != second and person not in people, source, "repeated claim")
            people.add(person)
            for evidence in (first, second):
                note = entries[evidence]
                who = note["RelatedEntityIds"]
                missed = visits[who[1]]
                check(note["Type"] == "RotaUncovered" and who[0] == owner and person in who[2:] and
                      missed["FixtureId"] in end["FixtureIds"] and missed["Venue"] == 1 and
                      person in missed["Outcome"]["LeftBehindIds"], source, "no shortage")
            back = visits[paid]
            check(back["Venue"] == 1 and person in back["Outcome"]["AttendeeIds"] and
                  end["CompletedOn"] < back["Outcome"]["ResolvedOn"] <= day, source, "no return")
            claims += 1
    return dict(build=build, seed=seed, policy=role, years=year, active=active,
                admissions=sum(b["AdmittedBy"] is not None for b in bids),
                exits=records["RotaResigned"], breaks=records["RotaLeave"], paid_cost=sum(p["Cost"] for p in visits.values()),
                visits=sum(len(p["Outcome"]["AttendeeIds"]) for p in visits.values()),
                short_lists=records["RotaUncovered"], followups=records["RotaFollowUp"], cash=team["Cash"],
                recurring_trials=len(trials), unsupported=gap, documented_returns=claims,
                waiting_days=days, sha256=digest)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("before", "after", "csv"):
        parser.add_argument(key, type=Path)
    args = parser.parse_args()
    rows = []
    for label, path in (("before", args.before), ("after", args.after)):
        for seed in (17, 99, 2026):
            for policy in ("expansion", "decentralized", "targeted", "controlled", "balanced"):
                for year in (1, 5, 10, 25, 50):
                    row = audit(label, path, seed, policy, year)
                    rows.append(row)
                    if year == 50:
                        print(*list(row.values())[:-1], flush=True)
    with args.csv.open("x", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


if __name__ == "__main__":
    main()
