"""Follow the original chair, every decision and the same dated outcomes in a regional role run."""
import argparse
import csv
import gzip
from collections import Counter
from datetime import date, timedelta
from hashlib import sha256
from pathlib import Path

from phase9_regional_budget import read, require


def measure(census, state):
    groups = {r["group"]: r["leader"] for r in census["rows"]}
    end = date.fromisoformat(state["CurrentDate"])
    origin = state["CircuitOrigin"]["Group"]
    people = {c["Id"]: date.fromisoformat(c["BirthDate"]) for c in state["Characters"]}
    teams = {g["Id"]: g for g in state["Organizations"] if g["Id"] in groups}
    require(origin in groups and groups.keys() == teams.keys(), "changed founding roll")

    def age(person):
        born = people[person]
        return end.year-born.year-((end.month, end.day) < (born.month, born.day))

    history = {event["Id"]: event for event in state["History"]}
    offices = dict(groups)
    seen = set()
    outcomes = Counter()
    for event in state["History"]:
        keys = event["RelatedEntityIds"]
        if event["Type"] not in ("LeadershipVacated", "LeadershipSuccession") or not set(keys).intersection(groups):
            continue
        who, group = keys[:2]
        require(group in groups and who in people, "unidentified successor")
        if event["Type"] == "LeadershipVacated":
            require(offices[group] == who, "another chair's vacancy")
            offices[group] = None
            outcomes["vacant"] += 1
        else:
            require(offices[group] != who, "same chair counted as transition")
            offices[group] = who
            seen.add(event["Id"])
            if group == origin:
                outcomes["own_changes"] += 1
    require(all(g["LeaderId"] == offices[group] for group, g in teams.items()), "lost transition")
    for decision in state["LeadershipDecisions"]:
        group = decision["OrganizationId"]
        if group not in groups:
            continue
        opening = history[decision["OpenedHistoryId"]]
        require(opening["Type"] == "LeadershipDecisionOpened" and opening["Date"] == decision["OpenedOn"]
                and group in opening["RelatedEntityIds"], "missing opening minute")
        outcomes["review"] += 1
        outcomes["own_review"] += int(group == origin)
        result = decision["Outcome"]
        if not result:
            outcomes["open"] += 1
            continue
        minute = history[result["HistoryId"]]
        leader = result["LeaderId"]
        winner = result["Kind"] == 1
        require(result["Kind"] in (0, 1) and winner == (decision["IncumbentAtOpening"] != leader) and
                minute["Date"] == result["ConcludedOn"] and
                minute["Type"] == ("LeadershipDecisionConcluded" if winner else "LeadershipRetained")
                and decision["Id"] in minute["RelatedEntityIds"] and group in minute["RelatedEntityIds"],
                "wrong result minute")
        if winner:
            entry = result["SuccessionHistoryId"]
            require(entry in seen and history[entry]["RelatedEntityIds"][:2] == [leader, group] and
                    history[entry]["Date"] == result["ConcludedOn"], "missing or repeated handover")
            seen.remove(entry)
            outcomes["successions"] += 1
        else:
            outcomes["retained"] += 1
    ages = list(map(age, groups.values()))
    return dict(organizations=len(groups), founders=sum(g["members"] for g in census["rows"]),
                members=sum(0 <= status <= 6 for g in teams.values() for status in g["Members"].values()),
                original_chair_age=age(groups[origin]), max_founder_chair_age=max(ages),
                chiefs_65plus=sum(a >= 65 for a in ages), reviews=outcomes["review"],
                retained=outcomes["retained"], open_reviews=outcomes["open"],
                vacancies=outcomes["vacant"], elected_changes=outcomes["successions"],
                other_changes=len(seen), own_reviews=outcomes["own_review"], own_changes=outcomes["own_changes"],
                changed_since_start=sum(groups[k] != offices[k] for k in groups))


def home_path(events, summary, start, end):
    """Only for this no-family-visit, no-unpaid-bill control."""
    require(summary["underpaid"] == 0 and summary["sundays"] == 0 and summary["notices"] == 0, "wrong control")
    days = [e for e in events if date.fromisoformat(e["on"]) < end]
    chores = [date.fromisoformat(e["on"]) for e in days if "Housework" in e["actions"]]
    require(len(chores) == summary["cooked"], "wrong housework count")
    points = 55
    observed_zero = 0
    last = None
    clock = start
    decisions = {date.fromisoformat(e["on"]) for e in days}
    dates = set(chores)
    while clock <= end:
        if clock != start and clock.weekday() == 0 and (last is None or (clock-last).days > 7):
            points = max(0, points-8)
        if clock in decisions:
            observed_zero += int(points == 0)
        if clock in dates:
            points = min(100, points+5)
            last = clock
        clock += timedelta(days=1)
    require((points, observed_zero) == (summary["support"], summary["unsupported"]), "unexplained support")
    return dict(chores=len(chores), schedule=sha256(",".join(map(str, chores)).encode()).hexdigest(),
                zero_support_weeks=observed_zero, support=points)


def compare(root, table):
    with table.open() as f:
        rows = list(csv.DictReader(f))
    require(len(rows) == len({(r["circuit"], r["actor"], r["years"]) for r in rows}), "duplicate endpoint")
    for row in rows:
        circuit = root / row["circuit"]
        census = read((circuit / "starts.json").read_bytes())
        raw = (circuit / row["actor"] / ("year-" + row["years"] + ".json")).read_bytes()
        require(sha256(raw).hexdigest() == row["digest"], "changed save")
        state = read(gzip.decompress(raw))
        require(state["CircuitOrigin"]["Key"] == row["circuit"] == census["key"] and
                state["CircuitOrigin"]["Seed"] == int(row["seed"]) == census["seed"] and
                state["PersonalCareer"]["CharacterId"]["Value"] == row["person"], "wrong save")
        stats = measure(census, state)
        folder = circuit / row["actor"]
        events = map(read, (folder / "decisions.jsonl").read_text().splitlines())
        summary = read((folder / ("summary-" + row["years"] + ".json")).read_bytes())
        require(summary["digest"] == row["digest"] and summary["support"] == int(row["support"]), "wrong summary")
        stats.update(home_path(events, summary, date.fromisoformat(census["epoch"]), date.fromisoformat(state["CurrentDate"])))
        yield dict(**{k: row[k] for k in ("circuit", "slot", "actor", "years", "seed")}, **stats)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("first", type=Path)
    cli.add_argument("second", type=Path)
    cli.add_argument("output", type=Path)
    args = cli.parse_args()
    base = Path(__file__).resolve().parents[2] / "docs/qa"
    data = list(compare(args.first, base / "PHASE_9_REGIONAL_ROLES.csv"))
    data.extend(compare(args.second, base / "PHASE_9_REGIONAL_DECADE.csv"))
    with args.output.open("x") as f:
        writer = csv.DictWriter(f, fieldnames=data[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(data)
    print("office endpoints", len(data))
