"""Audit matched service controls in PHASE_8_MATCH_CHRONICLE.md."""
import csv
import gzip
import json
from pathlib import Path
import sys

from phase8_service_audit import inspect, YEARS

ROUTES = ("historian", "press", "specialist")


def observe(root, arm, route, year):
    row, (owner, actor) = inspect(root, arm, route, 99, year)
    with gzip.open(root / f"{route}-99" / f"{route}-{year}.json") as stream:
        state = json.load(stream)
    ledger = {t["Id"]: t for t in state["Transactions"]}
    records = {h["Id"]: h for h in state["History"]}
    years = (set(), set())
    visits = {}
    recent = 0
    for plan in state["MatchdayPlans"]:
        visit = plan.get("Outcome")
        if (plan["OrganizationId"] != owner or not visit or not visit["AttendeeIds"]
                or plan.get("Cancellation") or plan["Cost"] <= 0):
            continue
        receipt = ledger[plan["TransactionId"]]
        assert receipt["Amount"] == -plan["Cost"] and receipt["Source"] == owner
        day = visit["ResolvedOn"]
        assert receipt["Date"] == plan["ConfirmedOn"] <= day == records[visit["HistoryId"]]["Date"]
        years[plan["Venue"]].add(day[:4])
        visits[visit["HistoryId"]] = visit
        recent += int(row["start"] <= day < row["until_exclusive"])
    sheets = [h for h in state["History"] if h["Type"] == "ServiceAcrossGenerations"]
    assert bool(sheets) == (arm == "after" and route == "historian" and year == 50)
    for sheet in sheets:
        group, source, first, last, witness, young = sheet["RelatedEntityIds"]
        assert state["FormatVersion"] >= 67 and group == owner and sheet["RestrictedTo"] == [owner]
        annual = records[source]["RelatedEntityIds"][1:]
        assert len(annual) == 50 and annual[0] == first and annual[-1] == last
        days = [visits[key]["ResolvedOn"] for key in annual]
        assert days == sorted(days) and len({day[:4] for day in days}) == 50
        assert witness in visits[first]["AttendeeIds"] and witness in visits[last]["AttendeeIds"]
        assert young in visits[last]["AttendeeIds"] and young not in visits[first]["AttendeeIds"]
        birthday = next(c["BirthDate"] for c in state["Characters"] if c["Id"] == young)
        assert days[0] < birthday < days[-1] == sheet["Date"]
        assert any(e["TriggeringHistoryId"] == source and e["SelectedChoiceId"] == "leave-in-records"
                   for e in state["TriggeredEvents"])
    invites = [h for h in state["History"] if h["Type"] == "ArchiveReturnRequested"]
    assert all(h["RestrictedTo"] == [] and h["RelatedEntityIds"][0] == actor["Value"] for h in invites)
    result = {k: row[k] for k in ("arm", "route", "seed", "year", "own_events", "own_print", "own_keep",
                                  "private_invitations", "cash", "longest_quiet")}
    home, away = years
    result.update(paid_recent=recent, home_years=len(home), away_years=len(away), both=len(home & away),
                  combined=len(home | away), mixed_decisions=len(sheets), private_returns=len(invites),
                  version=state["FormatVersion"], sha256=row["sha256"])
    flows = [{k: v for k, v in t.items() if k != "Id"} for t in state["Transactions"]]
    return result, (owner, actor, invites, flows, state["Organizations"], state["Characters"])


def report(before, after):
    for route in ROUTES:
        for year in YEARS:
            control, previous = observe(before, "before", route, year)
            current, now = observe(after, "after", route, year)
            assert previous == now
            if (route, year) == ("historian", 50):
                assert control["own_events"] == 0 and current["own_events"] == current["own_keep"] == 1
                assert current["paid_recent"] == 7 and current["private_returns"] == current["mixed_decisions"] == 1
                assert current["combined"] == 50 and current["home_years"] == 36 and current["away_years"] == 29
            else:
                assert control["sha256"] == current["sha256"]
            yield control
            yield current


if __name__ == "__main__":
    rows = list(report(Path(sys.argv[1]), Path(sys.argv[2])))
    writer = csv.DictWriter(sys.stdout, fieldnames=rows[0].keys(), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)
