"""Audit the notice and actual attendance trail in five --career-horizon 50 saves."""

import argparse
from collections import Counter
from datetime import date, timedelta
import gzip
import json
from pathlib import Path


def examine(root, route):
    prior = []
    for year in (1, 5, 10, 25, 50):
        with gzip.open(root / f"{route}-{year}.json", "rt", encoding="utf-8") as file:
            state = json.load(file)
        rows = [r for r in state["History"] if r["Type"].startswith("CityOuting")]
        if rows[:len(prior)] != prior:
            raise ValueError(f"Y{year} rewrote an earlier neighbourhood record")
        prior = rows
        holder = state["PersonalCareer"]["CharacterId"]["Value"]
        stamps = {(s["CharacterId"], s["FixtureId"]): s for s in state["PassportStamps"]}
        assigned, used = {}, set()
        dates, people, rosters, hosts, subjects = [], set(), set(), set(), []
        cancelled = 0
        for row in rows:
            day = date.fromisoformat(row["Date"])
            ids = row["RelatedEntityIds"]
            if row["RestrictedTo"] != [] or holder in ids:
                raise ValueError("A private roll call became public or booked the passive holder")
            if row["Type"] == "CityOutingProposed":
                first, second, *crew = ids
                if second in used or not 2 <= len(set(crew)) == len(crew) <= 3:
                    raise ValueError("A repeated outing, duplicate signup or invalid capacity")
                used.add(second)
                towns = {stamps[p, f]["City"] for p in crew for f in (first, second)}
                if len(towns) != 1:
                    raise ValueError("The sources do not share a city")
                for person in crew:
                    a, b = [date.fromisoformat(stamps[person, f]["Date"]) for f in (first, second)]
                    if not day - timedelta(days=90) <= a < b < day:
                        raise ValueError("The sources do not establish two recent visits")
                assigned[row["Id"]] = day + timedelta(days=7), crew, row["Description"]
                continue
            source, *arrived = ids
            due, crew, subject = assigned.pop(source)
            if day != due or subject != row["Description"] or arrived != [p for p in crew if p in arrived]:
                raise ValueError("Invalid date, topic or attendee")
            if len(arrived) < 2:
                if row["Type"] != "CityOutingLapsed":
                    raise ValueError("A lone attendee received group credit")
                cancelled += 1
                continue
            if row["Type"] != "CityOutingHeld":
                raise ValueError("Missing or unknown result")
            dates.append(day)
            people.update(arrived)
            rosters.add(frozenset(arrived))
            hosts.add(arrived[0])
            subjects.append(subject)
        if any(due <= date.fromisoformat(state["CurrentDate"]) for due, _, _ in assigned.values()):
            raise ValueError("Missing roll call")
        repeats = sum(a == b for a, b in zip(subjects, subjects[1:]))
        print(f"Y{year} held={len(dates)} lapsed={cancelled} hosts={len(hosts)} residents={len(people)} "
              f"rosters={len(rosters)} repeats={repeats} topics={dict(Counter(subjects))}")
    if len(rosters) < 2 or len(hosts) < 2:
        raise ValueError("No turnover in fifty seasons")


if __name__ == "__main__":
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("folder", type=Path)
    args.add_argument("--route", default="passive")
    params = args.parse_args()
    examine(params.folder, params.route)
