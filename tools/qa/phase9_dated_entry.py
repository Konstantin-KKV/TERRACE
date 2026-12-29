"""Audit paired Serbia road runs. Registration and a fare must be separate actions."""
import argparse
import csv
from datetime import date
from hashlib import sha256
from pathlib import Path

from phase9_neighbours import require
from phase9_regional_budget import read, verify


def check_trace(gates, decisions, row):
    stamps = {t["on"]: t for t in decisions if t["on"] < row["date"]}
    stops = [t for t in gates if t["on"] < row["date"]]
    require(len(stops) == row["considered"] == len({t["match"] for t in stops}) == len({t["on"] for t in stops}),
            "duplicate or missing date")
    for t in stops:
        week, day = t["on"], t["date"]
        require(week in stamps and 1 <= (date.fromisoformat(day) - date.fromisoformat(week)).days <= 7,
                "undated offer")
        require(t["applied"] == ("Register" in stamps[week]["actions"]) and
                (not t["applied"] or (t["identification"] and t["registration"] is None))
                and t["after"] == (t["identification"] and not t["applied"]), "false admission change")
        require(t["reasons"] and (not t["after"] or all(t["reasons"])), "credential bypass")
    return dict(blocked_home=sum(g["after"] and g["home"] for g in stops),
                blocked_away=sum(g["after"] and not g["home"] for g in stops),
                paid=sum(g["applied"] for g in stops))


def compare(root):
    retained = ("slot", "seed", "route", "target", "date", "cashEnd", "floor", "weeks", "underpaid",
                "periods", "considered", "unavailable", "unaffordable", "tickets", "admitted",
                "home", "away", "grounds", "trip_cost", "other_stamps", "digest")
    pairs = []
    result = []
    for route in ("road", "registered-road"):
        directory = root / ("101-2026-" + route)
        gates, decisions = ([read(l) for l in (directory / (file + ".jsonl")).read_text().splitlines()]
                            for file in ("gates", "decisions"))
        first = next(t for t in gates if t["identification"] and t["registration"] is None)
        digest = sha256((directory / "first-gate.json").read_bytes()).hexdigest()
        pairs.append((digest, first["on"], gates, decisions))
        for year in (1, 5, 10, 25, 50):
            row = verify(directory, year)
            require((row["route"], row["slot"], row["seed"]) == (route, 101, 2026), "wrong road arm")
            counts = check_trace(gates, decisions, row)
            require(counts["paid"] == int(route == "registered-road" and first["on"] < row["date"]),
                    "unexpected registration")
            result.append({k: row[k] for k in retained} | counts | {"before_action": digest})
    left, right = pairs
    require(left[:2] == right[:2] and
            [[d for d in trace if d["on"] < left[1]] for trace in left[2:]] ==
            [[d for d in trace if d["on"] < right[1]] for trace in right[2:]], "arms differ before registration")
    key = lambda t: (t["match"], t["date"], t["on"], t["home"])
    require(list(map(key, left[2])) == list(map(key, right[2])), "different fixture exposure")
    return result


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("root", type=Path)
    cli.add_argument("csv", type=Path)
    args = cli.parse_args()
    rows = compare(args.root)
    with args.csv.open("x", newline="") as output:
        writer = csv.DictWriter(output, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    print("Paired road endpoints", len(rows))
