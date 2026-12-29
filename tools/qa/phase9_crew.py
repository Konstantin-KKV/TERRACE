"""Paired pilot check for a volunteer who has already signed up."""
import csv
import gzip
import json
from decimal import Decimal
from hashlib import sha256
from pathlib import Path
import argparse


def verify(ok, message):
    if not ok:
        raise ValueError(message)


def measure(prefix, seed, route, year):
    folder = Path(f"{prefix}-{seed}-{route}")
    log = Path(str(folder) + ".log").read_text()
    raw = (folder / f"{route}-{year}.json").read_bytes()
    digest = sha256(raw).hexdigest()
    verify(f"reload=identical bytes={len(raw)} sha256={digest}" in log and log.count("CAREER HORIZON PASS") == 1, folder)
    state = json.loads(gzip.decompress(raw), parse_float=Decimal)
    verify(state["CurrentDate"] == f"{2026+year}-07-01", "date")
    career = state["PersonalCareer"]
    member = career["CharacterId"]["Value"]
    owner = state["SelectedOrganizationId"]
    bills = {t["Id"]: t for t in state["Transactions"]}
    savings = sum(t["Amount"] for t in bills.values() if member in (t["Source"], t["Destination"]))
    group = next(o for o in state["Organizations"] if o["Id"] == owner)
    stamps = {s["FixtureId"] for s in state["PassportStamps"] if s["CharacterId"] == member}
    trips = {p["FixtureId"]: p for p in state["MatchdayPlans"] if p["OrganizationId"] == owner
             and p.get("Outcome") and p["Cost"] > 0}
    duties = {d["Subject"]: d for d in (career.get("Duties") or []) if d["Kind"] == 0}
    away = {v["Fixture"]["Value"]: v for v in career["AwayDays"] if v["Choice"] == 0}
    for key, visit in away.items():
        if visit["Result"] == 0:
            verify(key in stamps and key in trips and member in trips[key]["Outcome"]["AttendeeIds"], "phantom attendance")
        elif visit["Result"] == 1:
            verify(key not in trips and key not in stamps, "phantom lost departure")
    for line in log.splitlines():
        if not line.startswith("CREW DESK "):
            continue
        _, _, date, match, price, remaining, hours, paid = line.split()
        if date >= state["CurrentDate"]:
            continue
        verify(match in away and away[match]["ChosenOn"] < date < away[match]["Day"], "new or late choice")
        if route == "crew-cover":
            plan = trips[match]
            debit = bills[plan["TransactionId"]]
            duty = duties[plan["Id"]]
            verify(debit["Source"] == owner and -debit["Amount"] == plan["Cost"] == Decimal(price.split("=")[1])
                   and date == plan["ConfirmedOn"] == debit["Date"] == duty["Day"]
                   and int(hours.split("=")[1]) == duty["Hours"] and paid == "paid=True", "payment or time mismatch")
        else:
            verify(paid == "paid=False" and match not in trips, "automatic charge")
    return dict(seed=seed, route=route, years=year, signed=len(away),
                travelled=sum(v["Result"] == 0 for v in away.values()),
                no_transport=sum(v["Result"] == 1 for v in away.values()),
                staff_hours=sum(d["Hours"] for d in duties.values()), attended=len(stamps),
                personal=savings, group=group["Cash"], health=career["Health"], family=career["FamilySupport"],
                sha256=digest)


def compare(prefix):
    for seed in (99, 2026):
        for year in (1, 5, 10):
            control, wait, pay = [measure(prefix, seed, route, year) for route in ("crew", "crew-watch", "crew-cover")]
            verify(control["sha256"] == wait["sha256"], "daily observation drift")
            if year < 10:
                verify(wait["sha256"] == pay["sha256"], "premature divergence")
            else:
                verify(pay["travelled"] > wait["travelled"] and pay["no_transport"] < wait["no_transport"] and
                       pay["staff_hours"] > wait["staff_hours"], "no new real paid attendance")
            yield from (control, wait, pay)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prefix")
    parser.add_argument("file", type=Path)
    args = parser.parse_args()
    rows = list(compare(args.prefix))
    with args.file.open("x", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    print(f"{len(rows)} checked campaigns and checkpoints")
