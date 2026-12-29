"""Audit city introductions, time budgets and skill transmission in paired careers."""
import argparse
import csv
import gzip
import json
from datetime import date, timedelta
from decimal import Decimal
from hashlib import sha256
from pathlib import Path

from phase9_readers import audit as check_issues, require

PATHS = ("household", "family-calendar", "family-city", "press-notes", "press-city",
         "crew-watch", "crew-cover", "crew-city")


def household(career, member, bills, end):
    actions = career["Activities"]
    plans = [a for a in actions if a["Kind"] in (5, 6)]
    require(len({a['TransactionId'] for a in plans}) == len(plans), 'family payment reused')
    prepaid = [a for a in actions if a["Kind"] == 1 and not a["TransactionId"]]
    booked = set()
    for plan in plans:
        bill = bills[plan["TransactionId"]]
        count = 4 if plan["Kind"] == 5 else 1
        require(plan["Hours"] == 1 and bill["Amount"] == -5*count and bill["Source"] == member
                and bill["Date"] == plan["On"], "missing household debit")
        paid = date.fromisoformat(plan["On"])
        first = paid + timedelta(days=7 - (paid.weekday() + 1) % 7)
        for week in range(count):
            day = first + timedelta(weeks=week)
            require(day not in booked, "double booking")
            booked.add(day)
    dates = {date.fromisoformat(a["On"]) for a in prepaid if a["Hours"] == 3}
    require(len(prepaid) == len(dates) and dates == {d for d in booked if d <= end}, "missing family activity")
    return dict(plans=len(plans), prepaid_cost=5*len(booked), prepaid_done=len(dates),
                pending=len(booked)-len(dates), prepaid_hours=len(plans)+3*len(dates),
                individual_family=sum(a["Kind"] == 1 and bool(a["TransactionId"]) for a in actions))


def city(career, member, bills, history, meetings):
    visits = career.get("CityVisits") or []
    tasks = {a["RecordId"]["Value"]: a for a in career["Activities"]}
    answers = [h for h in history.values() if h["Type"] in ("CityInvitationAccepted", "CityInvitationDeclined")]
    replies = {h["RelatedEntityIds"][2]: h for h in answers}
    require(len(replies) == len(answers) == len(visits), "multiple answers")
    used, hosts, stayed, returned = set(), set(), set(), set()
    cost = hours = 0
    previous = None
    for v in visits:
        payment, meeting, receipt = v["Payment"], v["Meeting"]["Value"], v["Receipt"]["Value"]
        host, group, on = v["Host"]["Value"], v["Group"]["Value"], v["On"]
        bill, note, record = bills[payment], meetings[meeting], history[receipt]
        require(payment not in used and bill["Amount"] == -3 and bill["Source"] == member
                and note["Kind"] == 0 and note["Hours"] == 2 and note["Counterpart"] == v["Host"]
                and record["Type"] == "CityVisit" and record["RelatedEntityIds"][:5] ==
                [member, group, host, meeting, payment] and on == bill["Date"] == record["Date"] == note["On"],
                "unearned introduction")
        used.add(payment)
        hosts.add(host)
        cost -= bill["Amount"]
        hours += note["Hours"]
        reply = replies[receipt]
        links = reply["RelatedEntityIds"]
        require(reply["Date"] == on and links[:3] == [member, host, receipt], "reply belongs to another person")
        if reply["Type"] == "CityInvitationAccepted":
            job = tasks[links[3]]
            require(job["Kind"] == 3 and job["On"] == on and job["Hours"] == 3 and not job["TransactionId"],
                    "unworked shift")
            stayed.add(receipt)
            hours += job["Hours"]
        else:
            require(len(links) == 3, "decline created work")
        if previous:
            gap = (date.fromisoformat(on)-date.fromisoformat(previous["On"])).days
            if gap == 7:
                source = previous["Receipt"]["Value"]
                require(source in stayed and previous["Group"] == v["Group"] and previous["Host"] == v["Host"],
                        "missing workmate")
                returned.add(source)
            else:
                require(gap >= 90, "premature return")
        previous = v
    return dict(visits=len(visits), hosts=len(hosts), stays=len(stayed), declined=len(visits)-len(stayed),
                followups=len(returned), city_hours=hours, city_cost=cost), visits


def measure(state):
    career = state["PersonalCareer"]
    member = career["CharacterId"]["Value"]
    bills = {t["Id"]: t for t in state["Transactions"]}
    history = {h["Id"]: h for h in state["History"]}
    meetings = {m["RecordId"]["Value"]: m for m in career["Commitments"]}
    duties = {d["Record"]["Value"]: d for d in career["Duties"]}
    skills = {person["Id"]: person["Skills"] for person in state["Characters"]}
    family = household(career, member, bills, date.fromisoformat(state["CurrentDate"]))
    neighbourhood, visits = city(career, member, bills, history, meetings)
    teaching = [h for h in history.values() if h["Type"] in ("PersonalProjectOffered", "PersonalRequestAnswered")]
    pupils = {}
    for lesson in teaching:
        actor, pupil, group, task, intake, _ = lesson["RelatedEntityIds"]
        work = duties[task]
        receipt, = [m for m in meetings.values() if m["On"] == lesson["Date"] and
                    m["Subject"] == task and history[m["RecordId"]["Value"]]["RelatedEntityIds"]
                    == [actor, group, pupil, task]]
        skill = {0: 1, 1: 0}[work["Kind"]]
        require(actor == member and work["Day"] < lesson["Date"] == receipt["On"] and
                work["Group"]["Value"] == group and receipt["Counterpart"]["Value"] == pupil and
                receipt["Subject"] == task and receipt["Hours"] == 2 and skill in skills[pupil] and
                history[intake]["Type"] == "SupporterCameOfAge" and pupil not in pupils, "invalid pupil or source")
        pupils[pupil] = lesson["Date"]
    later = {v["Host"]["Value"] for v in visits if pupils.get(v["Host"]["Value"], "9999") < v["On"]}
    papers = check_issues({"FanzineIssues": [], **state})
    return dict(**family, **neighbourhood, initiated=sum(t["Type"] == "PersonalProjectOffered" for t in teaching),
                answered=sum(t["Type"] == "PersonalRequestAnswered" for t in teaching),
                learners=len(pupils), later_hosts=len(later), teaching_hours=2*len(pupils),
                contacts=sum(r["IsKnown"] for r in state["Relationships"] if r["From"] == member),
                bookings=sum(w["Kind"] == 0 for w in duties.values()),
                **{k: papers[k] for k in ("issues", "private_copies", "stamps", "personal", "group", "family", "health")})


def compare(prefix):
    for seed in (99, 2026):
        for years in (1, 5, 10):
            results = {}
            for route in PATHS:
                directory = Path(f"{prefix}-{seed}-{route}")
                log = Path(str(directory) + ".log").read_text()
                data = (directory / f"{route}-{years}.json").read_bytes()
                digest = sha256(data).hexdigest()
                require(log.count("CAREER HORIZON PASS") == 1 and log.count("reload=identical") == 3 and
                        f"reload=identical bytes={len(data)} sha256={digest}" in log, "unverified save")
                state = json.loads(gzip.decompress(data), parse_float=Decimal)
                require(state["CurrentDate"] == f"{2026+years}-07-01", "date")
                row = dict(seed=seed, route=route, years=years, **measure(state), sha256=digest)
                require(min(row["personal"], row["group"]) >= 0 and not state["PersonalCareer"]["IsRetired"],
                        "negative funds or retired")
                results[route] = row
            require(results["family-calendar"]["prepaid_done"] > results["household"]["prepaid_done"] == 0,
                    "no subscription effect")
            for path, previous in (("press-city", "press-notes"), ("family-city", "family-calendar"),
                                   ("crew-city", "crew-cover")):
                new, old = results[path], results[previous]
                require(new["followups"] > old["visits"] == 0, "no earned return")
                if years == 10:
                    require(new["learners"] > old["learners"] and new["stamps"] != old["stamps"],
                            "no distinct teaching and attendance outcomes")
            yield from results.values()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prefix")
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    rows = list(compare(args.prefix))
    with args.output.open("x", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    print("NEIGHBOURS PASS", len(rows))
