"""Reconcile two matched Phase 7.1 series and print the event and eligibility audit as Markdown."""
import argparse
import gzip
import json
from collections import Counter
from datetime import date
from pathlib import Path

from phase71_campaigns import GROUP, PERSONAL, SEEDS, YEARS

ROUTINES = ("dues-review", "fixture-reflection")
RETURNS = ("return-trip-v1", "return-home-v1", "return-repair-v1")
PRACTICE = {"lead-route": 1, "edit-programme": 0}
POLICIES = PERSONAL + GROUP


def audit(file, seed):
    with gzip.open(file) as data:
        world = json.load(data)
    history = {e["Id"]: e for e in world["History"]}
    events = {e["Id"]: e for e in world["TriggeredEvents"]}
    people = {e["Id"]: e for e in world["Characters"]}
    visits = {p["Outcome"]["HistoryId"]: p for p in world["MatchdayPlans"] if p["Outcome"]}
    matches = {f["Id"]: f for f in world["Fixtures"]}
    payments = {t["Id"]: t for t in world["Transactions"]}
    answers = {d["Id"]: {o["Id"] for o in d["Choices"]} for d in world["EventDefinitions"]}
    receipt = Counter((e["Type"], e["Date"], *e["RelatedEntityIds"][:3]) for e in history.values()
                      if e["Type"] in {"EventTriggered", "EventResolved", "EventSuperseded"})
    result = [e for e in history.values() if e["Type"] in ("StandPairMissed", "StandPairCloser", "StandPairTrained")]
    last = {}
    return_year = {}
    c = Counter()

    def check(value, error):
        if not value:
            raise ValueError(f"{file} · {error}")

    check(world["RandomSeed"] == seed and world["CurrentDate"] == "2076-07-01", "wrong endpoint")
    check(len(events) == len(world["TriggeredEvents"]) and len(history) == len(world["History"]), "duplicate ID")
    for e in events.values():
        day = e["TriggeredOn"]
        org, kind, pair = e["OrganizationId"], e["DefinitionId"], e["EligibleCharacterIds"]
        source = history[e["TriggeringHistoryId"]]
        answer = e["SelectedChoiceId"]
        check(source["Date"] == day and all(i in people for i in pair), "cause or participants")
        check(not answer or answer in answers[kind] and e["ResolvedOn"], "unsupported choice")
        receipt["EventTriggered", day, e["Id"], org, source["Id"]] -= 1
        if e["ResolvedOn"]:
            receipt["EventResolved" if answer else "EventSuperseded", e["ResolvedOn"], e["Id"], org, source["Id"]] -= 1
        end = next(y for y in YEARS if day <= f"{2026 + y}-07-01")
        c["events"] += 1
        c["kind", kind] += 1
        c["answer", answer or ("expired" if e["ResolvedOn"] else "pending")] += 1
        c["period", end] += 1
        if kind in ROUTINES:
            prior = last.get((org, kind))
            same = prior and prior["EligibleCharacterIds"] == pair
            repeat = bool(same and answer and answer == prior["SelectedChoiceId"])
            c["repeat"] += int(repeat)
            c["same"] += int(bool(same))
            c["routine"] += 1
            c["period-repeat", end] += int(repeat)
            if day >= "2026-08-01":
                check(len(pair) >= 2, "solo routine after opening")
            c["solo" if len(pair) <= 1 else "pair" if len(pair) == 2 else "3–9" if len(pair) < 10 else "10+"] += 1
            last[org, kind] = e
        if kind not in RETURNS:
            continue
        c["returns"] += 1
        c["period-return", end] += 1
        year = int(day[:4])
        check(year - return_year.get(org, 0) >= 3, "cooldown")
        return_year[org] = year
        c["month", day[5:7]] += 1
        check(source["RestrictedTo"] == [org] and source["Type"] == "StandPairReturned", "private return source")
        owner, earlier, one, two, mentor, learner = source["RelatedEntityIds"]
        prior = events[earlier]
        check(org == owner == prior["OrganizationId"] and pair == prior["EligibleCharacterIds"] == [mentor, learner]
              and prior["DefinitionId"] == "fixture-reflection" and prior["ResolvedOn"] < day
              and prior["SelectedChoiceId"] in {"share-support", "keep-distance"}
              and year - int(prior["TriggeredOn"][:4]) in (1, 2), "broken chain")

        def visit(item):
            p = visits[item]
            t = payments[p["TransactionId"]]
            game = matches[p["FixtureId"]]
            check(p["OrganizationId"] == org and p["Cost"] > 0 and not p.get("Cancellation")
                  and set(pair).issubset(p["Outcome"]["AttendeeIds"]) and t["Amount"] == -p["Cost"]
                  and t["Source"] == org and t["Date"] == p["ConfirmedOn"] and game["Date"] == p["Outcome"]["ResolvedOn"],
                  "unpaid or missing visit")
            score = game["Result"]
            diff = (score["HomeGoals"] - score["AwayGoals"]) * (1 if p["Venue"] == 0 else -1)
            return game["Date"], p["Venue"], (diff > 0) - (diff < 0)

        a, b = visit(one), visit(two)
        check(a[0] == prior["TriggeredOn"] and b[0] == day and a[1] != b[1] and a[2] != b[2], "wrong return")
        key = RETURNS[2] if prior["SelectedChoiceId"] == "keep-distance" else RETURNS[0] if b[1] else RETURNS[1]
        check(kind == key, "wrong decision fork")
        c["result", b[2]] += 1
        if not answer or answer == "leave-apart":
            continue
        due = 42 if answer in PRACTICE else 14
        rows = [r for r in result if r["RelatedEntityIds"][0] == e["Id"]]
        check(len(rows) == int((date.fromisoformat(world["CurrentDate"]) - date.fromisoformat(e["ResolvedOn"])).days >= due),
              "missing or premature result")
        if not rows:
            continue
        r = rows[0]
        result.remove(r)
        check((date.fromisoformat(r["Date"]) - date.fromisoformat(e["ResolvedOn"])).days == due
              and r["RelatedEntityIds"][:5] == [e["Id"], org, source["Id"], mentor, learner]
              and r["RestrictedTo"] == [org], "misdated or leaked result")
        if r["Type"] == "StandPairTrained":
            third = visit(r["RelatedEntityIds"][5])
            check(answer in PRACTICE and PRACTICE[answer] in people[learner]["Skills"] and third[1] == b[1]
                  and e["ResolvedOn"] < third[0] <= r["Date"], "unearned skill")
        elif r["Type"] == "StandPairCloser":
            check(answer in ("reopen-dialogue", "keep-pair"), "unearned tie")
        c[r["Type"]] += 1
    check(not result and not any(receipt.values()), "unlinked records")
    return c


def summarise(folder):
    report = {}
    for policy in POLICIES:
        report[policy] = Counter()
        for seed in SEEDS:
            report[policy].update(audit(folder / f"seed{seed}" / policy / f"{policy}-50.json", seed))
    return report


def render(before, after):
    left, right = sum(before.values(), Counter()), sum(after.values(), Counter())
    print("### Matched event records\n")
    print("Each policy combines two 50-year careers. Each column pair follows the earlier and later series. "
          "Repeat counts require the same organization, routine, ordered eligible list and answer as the preceding occurrence. "
          "Other organizations and unrelated decisions in between do not break a repeat.\n")
    print("| Policy | All events | Routine events | Repeated answers | Returns | Trained | Closer | Missed |")
    print("|---|---:|---:|---:|---:|---:|---:|---:|")
    for policy in [*POLICIES, "Total"]:
        a, b = (before[policy], after[policy]) if policy in after else (left, right)
        values = [f"{a[k]} → {b[k]}" for k in ("events", "routine", "repeat")]
        values += [str(b[k]) for k in ("returns", "StandPairTrained", "StandPairCloser", "StandPairMissed")]
        print(f"| {policy} | " + " | ".join(values) + " |")
    print("\n| Through year | Events | Repeated answers | Returns |")
    print("|---|---:|---:|---:|")
    for horizon in YEARS:
        def events(c, field):
            return sum(c[field, y] for y in YEARS if y <= horizon)
        cells = [f"{events(left, k)} → {events(right, k)}" for k in ("period", "period-repeat")]
        print(f"| {horizon} | " + " | ".join(cells) + f" | {events(right, 'period-return')} |")
    print("\n| Distribution | Earlier | Later |")
    print("|---|---:|---:|")
    for name in ("solo", "pair", "3–9", "10+", "same"):
        print(f"| Routine eligibility · {name} | {left[name]} | {right[name]} |")
    for field in ("kind", "answer", "month", "result"):
        values = sorted(k[1] for k in set(left) | set(right) if isinstance(k, tuple) and k[0] == field)
        for value in values:
            print(f"| {field} · {value} | {left[field,value]} | {right[field,value]} |")
    print("\nEligibility counts invitations, including opening events whose eligible list can be empty or solo. "
          "The same row counts unchanged ordered eligibility regardless of response. "
          "Month and result refer to the paid return only. A loss is −1, a draw 0 and a win 1 from the group’s side. "
          "A missed assignment does not teach a skill. No additional event is counted for that outcome.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("current", type=Path)
    args = parser.parse_args()
    render(summarise(args.baseline), summarise(args.current))
