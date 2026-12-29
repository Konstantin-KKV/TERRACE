"""Cross-check matched weekly career runs against dated saves and the decision trace."""
import argparse
import csv
import gzip
import json
from collections import Counter
from datetime import date, timedelta
from decimal import Decimal
from hashlib import sha256
from pathlib import Path

from phase9_neighbours import household, require

ROUTES = ("quiet", "notice", "family", "local", "road", "work")
MODES = ("HomeTicket", "AwayRail", "AwayExpress", "AwayFirst", "AwayReturn", "AwayBus")
ACTION = {0: "Rest", 4: "Housework", 5: "FamilySundays", 6: "SingleSunday"}


def read(text):
    return json.loads(text, parse_float=Decimal)


def verify_stay(ticket, proof, member, day):
    stay = ticket["Stay"]
    clock = stay["Schedule"]
    route = [clock[k]["Value"] for k in ("Origin", "Destination")]
    refs = [member, ticket["Id"]["Value"], ticket["FixtureId"]["Value"],
            ticket["TransactionId"], ticket["BookedId"]["Value"], *route]
    require(proof["RelatedEntityIds"] == refs and proof["RestrictedTo"] == []
            and ticket["BookedOn"] == proof["Date"] <= stay["Deadline"] < day == stay["Match"]
            and ticket["Cost"] == stay["Rooms"] + stay["Fare"] and stay["Rooms"] > 0
            and min(clock["Outward"], clock["Return"]) > 0 and clock["Matchday"] == ticket["Hours"]
            and sum(clock[k] for k in ("Outward", "Matchday", "Return")) > 10, "room or travel mismatch")


def verify_trace(events, first, end, recorded, debits):
    days = [e for e in events if e["on"] < end]
    a = date.fromisoformat(first)
    span = (date.fromisoformat(end) - a).days
    require([e["on"] for e in days] == [(a + timedelta(days=d)).isoformat() for d in range(0, span, 7)],
            "missing weekly observation")
    require(Counter((e["on"], k) for e in days for k in e["actions"]) == recorded, "commands differ from diary")
    for e in days:
        require(e["before"] - e["after"] == debits[e["on"]], "unexplained decision debit")
    return len(days), sum(bool(e["actions"]) for e in days), sum(e["home"] is not None for e in days)


def verify_cash(payments, owner, row):
    private = [t for t in payments if owner in (t["Source"], t["Destination"])]
    index = {t["Id"]: t for t in private}
    require(len(index) == len(private), "duplicate personal payment")
    opening = [t["Amount"] for t in private if t["Category"] == "Personal: Starting savings"]
    require(opening == [row["opening"]] and sum(t["Amount"] for t in private) == row["cashEnd"] >= 0
            and -sum(t["Amount"] for t in private if t["Amount"] < 0) == row["spent"]
            and row["income"] + row["opening"] == row["spent"] + row["cashEnd"], "unbalanced personal cash")
    return index


def verify_rest(state, row, commands):
    # This experiment expects one night between planning and delivery.
    # The game also permits later dates, release and displacement.
    career = state["PersonalCareer"]
    member = row["person"]
    plans = career.get("RestPlans", [])
    notes = [h for h in state["History"] if h["Type"] == "PersonalRestReserved"]
    items = {a["RecordId"]["Value"]: a for a in career["Activities"] if a["Kind"] == 0}
    history = {h["Id"]: h for h in state["History"] if h["Type"] == "PersonalActivity"}
    require(len(plans) == row.get("plans", 0) == len(notes), "reservation count")
    done = set()
    for i, (p, h) in enumerate(zip(plans, notes), 1):
        day = p["On"]
        require(p["Number"] == i and p["Booked"] == h["Date"]
                and (date.fromisoformat(h["Date"]) + timedelta(days=1)).isoformat() == day
                and h["RestrictedTo"] == [] and h["RelatedEntityIds"] == [member], "private rest terms")
        commands[p["Booked"], "PlanRest"] += 1
        if day > row["date"]:
            require(p["Closed"] is None and p["Result"] is None and p["After"] is None, "early recovery")
            continue
        rest = [(k, a) for k, a in items.items() if a["On"] == day]
        require(p["Result"] == 0 and p["Closed"] == day and len(rest) == 1
                and 0 <= p["Before"] <= 100 and p["After"] == min(100, p["Before"]+18), "wrong recovery")
        key, a = rest[0]
        record = history[key]
        require(a["TransactionId"] is None and a["Hours"] == 2 and key not in done and record["Date"] == day
                and record["RestrictedTo"] == [] and record["RelatedEntityIds"] == [member, h["Id"]],
                "reused, public or paid rest")
        done.add(key)
    require(len(done) == row.get("recovered", 0), "recovery count")
    return done


def verify_registration(state, row, member, pay, commands, charges):
    """Match the player's action to one hour, one private debit and the dated card."""
    commits = [a for a in state["PersonalCareer"].get("Commitments", []) if a["Kind"] == 10]
    records = [h for h in state["History"] if h["Type"] == "PersonalCredentialIssued"
               and h["RelatedEntityIds"][0] == member]
    cards = [(p["Id"]["Value"], c) for p in state.get("ClubTransitions", []) for c in p["Credentials"]
             if c["CharacterId"]["Value"] == member and c["SponsorId"] is None]
    fees = [p for p in pay.values() if p["Category"] == "Personal: Fan ID registration"]
    require(len(commits) == len(records) == len(cards) == len(fees) <= 1, "wrong registration count")
    if not commits:
        return 0
    policy, card = cards[0]
    note, action, fee = records[0], commits[0], fees[0]
    on = action["On"]
    require(row["route"] == "registered-road" and note["Id"] == action["Subject"] == card["RecordId"]["Value"]
            and note["RelatedEntityIds"] == [member, policy, fee["Id"]] and action["Hours"] == 1
            and note["Date"] == on == card["IssuedOn"] == fee["Date"] and on <= row["date"]
            and fee["Amount"] == -8 and fee["Source"] == member, "unmatched personal registration")
    commands[on, "Register"] += 1
    charges[on] += 8
    return 1


def verify(root, year):
    row = read((root / f"summary-{year}.json").read_bytes())
    raw = (root / f"year-{year}.json").read_bytes()
    require(raw == (root / f"reload-{year}.json").read_bytes() and sha256(raw).hexdigest() == row["digest"],
            "different bytes on reload")
    state = read(gzip.decompress(raw))
    end = row["date"]
    career = state["PersonalCareer"]
    member = career["CharacterId"]["Value"]
    require(end == state["CurrentDate"] and year == row["target"] and member == row["person"]
            and row["health"] == career["Health"] and row["support"] == career["FamilySupport"],
            "wrong career or checkpoint")
    pay = verify_cash(state["Transactions"], member, row)
    family = household(career, member, pay, date.fromisoformat(end))
    commands, charges = Counter(), Counter()
    planned = verify_rest(state, row, commands)
    registration = verify_registration(state, row, member, pay, commands, charges)
    for a in career["Activities"]:
        if a["Kind"] == 1 or a["RecordId"]["Value"] in planned:
            continue
        commands[a["On"], ACTION[a["Kind"]]] += 1
        if a["TransactionId"]:
            charges[a["On"]] -= pay[a["TransactionId"]]["Amount"]
    stamps = [s for s in state["PassportStamps"] if s["CharacterId"] == member]
    games = {s["FixtureId"]: s for s in stamps}
    require(len(games) == len(stamps) == row["home"] + row["away"]
            and sum(s["Venue"] == 1 for s in stamps) == row["away"], "passport mismatch")
    dates = {f["Id"]: f["Date"] for f in state["Fixtures"]}
    receipts = [h for h in state["History"] if h["Type"] == "PrivateAwayStay"]
    stays = {h["RelatedEntityIds"][1]: h for h in receipts}
    require(len(stays) == len(receipts) == row["stays"], "duplicate or missing room receipt")
    used = set()
    for t in career["Trips"]:
        game, key = t["FixtureId"]["Value"], t["TransactionId"]
        require(key not in used and pay[key]["Amount"] == -t["Cost"] and pay[key]["Date"] == t["BookedOn"]
                and pay[key]["Source"] == member, "unpaid or reused fare")
        used.add(key)
        charges[t["BookedOn"]] += t["Cost"]
        commands[t["BookedOn"], MODES[t["Travel"]] + ("+rooms" if t.get("Stay") else "")] += 1
        require((t["Result"] is None) == (dates[game] > end), "wrong settlement date")
        if t["Result"] in (0, 1):
            require(game in games and games[game]["Date"] == dates[game], "admission lacks stamp")
        if t.get("Stay"):
            verify_stay(t, stays.pop(t["Id"]["Value"]), member, dates[game])
    require(not stays and len(used) == row["tickets"] and
            row["considered"] == row["unavailable"] + row["unaffordable"] + row["tickets"], "wrong route totals")
    trace = [read(line) for line in (root / "decisions.jsonl").read_text().splitlines()]
    require(verify_trace(trace, career["StartedOn"], end, commands, charges) ==
            (row["periods"], row["visits"], row["notices"]), "wrong sample totals")
    actual = sum(t["Result"] in (0, 1) for t in career["Trips"])
    require(actual == row["admitted"] and family["plans"] == row["sundays"]
            and sum(a["Hours"] for a in career["Activities"] if a["Kind"] != 1) + registration == row["activityHours"]+2*len(planned),
            "wrong attendance or activity hours")
    return dict(**row, completed_sundays=family["prepaid_done"], pending_sundays=family["pending"],
                other_stamps=len(games)-actual, shared=sum(t["Result"] == 1 for t in career["Trips"]),
                trip_cost=sum(-pay[k]["Amount"] for k in used))


def compare(directory, slots, seed, years, baseline=None, family=False):
    for slot in slots:
        for y in years:
            rows = []
            routes = ("road", "family", "sunday") if family else (("work", "work-first", "work-rest") if baseline else ROUTES)
            for policy in routes:
                row = verify(directory / f"{slot}-{seed}-{policy}", y)
                require((slot, seed, policy) == (row["slot"], row["seed"], row["route"]), "mismatched path")
                if baseline and policy in ("work", "road", "family"):
                    prior = baseline / f"{slot}-{seed}-{policy}" / f"year-{y}.json"
                    require(row["digest"] == sha256(prior.read_bytes()).hexdigest(), "base career changed")
                rows.append(row)
            require(len({(r["country"], r["person"], r["opening"], r["periods"], r["date"]) for r in rows}) == 1,
                    "different actor or observation horizon")
            yield from rows


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("directory", type=Path)
    cli.add_argument("csv", type=Path)
    cli.add_argument("--slots", nargs="+", type=int, default=[101, 201, 301, 1501, 1521])
    cli.add_argument("--years", nargs="+", type=int, default=[1, 5])
    cli.add_argument("--seed", type=int, default=99)
    cli.add_argument("--against", type=Path, help="replay prior controls for recovery or Sunday choices")
    cli.add_argument("--family", action="store_true", help="compare road, four prepaid Sundays and one")
    args = cli.parse_args()
    checked = list(compare(args.directory, args.slots, args.seed, args.years, args.against, args.family))
    with args.csv.open("x") as f:
        writer = csv.DictWriter(f, fieldnames=checked[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(checked)
    print(f"{len(checked)} restored regional checkpoints")
