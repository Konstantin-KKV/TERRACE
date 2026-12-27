"""Independent check of passive career milestones. Read saves without rewriting them."""
from datetime import date
from pathlib import Path
import argparse
import gzip
import json


def check(folder):
    prior = []
    for year in (1, 5, 10, 25, 50):
        with gzip.open(folder / f"passive-{year}.json", "rt", encoding="utf-8") as file:
            state = json.load(file)
        rows = state["History"]
        if prior != rows[:len(prior)]:
            raise ValueError(f"History changed at year {year}")
        prior = rows
        people = {c["Id"]: c for c in state["Characters"]}
        events = {h["Id"]: h for h in rows}
        decisions = {d["Id"]: d for d in state["LeadershipDecisions"]}
        retired = [h for h in rows if h["Type"] == "NpcLeaderSteppedBack"]
        reviews = [h for h in rows if h["Type"] == "VacancyShortlist"]
        for step in retired:
            outgoing, group = step["RelatedEntityIds"]
            if people[outgoing].get("SteppedBackOn") != step["Date"]:
                raise ValueError("A veteran lost the date they left office")
            appointments = [h for h in rows if h["Type"] == "LeadershipSuccession"
                            and group in h["RelatedEntityIds"] and h["Date"] == step["Date"]]
            if len(appointments) != 1 or outgoing in appointments[0]["RelatedEntityIds"]:
                raise ValueError("Missing or repeated appointment")
        for entry in reviews:
            group, vote, step, former, opening, settled, succession, *candidates = entry["RelatedEntityIds"]
            question = decisions[vote]
            result = question["Outcome"]
            on = date.fromisoformat(entry["Date"])
            if (events[step] not in retired or events[step]["RelatedEntityIds"] != [former, group]
                    or entry["RestrictedTo"] != [group] or question["OrganizationId"] != group
                    or question["OpenedHistoryId"] != opening or result["HistoryId"] != settled
                    or result["SuccessionHistoryId"] != succession or result["LeaderId"] not in candidates
                    or any(events[i]["Date"] != entry["Date"] for i in (step, opening, settled, succession))):
                raise ValueError("Broken link between retirement and appointment")
            if len(set(candidates)) != len(candidates) or len(candidates) not in (2, 3) or former in candidates:
                raise ValueError("Invalid shortlist")
            for candidate in candidates:
                birth = date.fromisoformat(people[candidate]["BirthDate"])
                age = on.year - birth.year - ((on.month, on.day) < (birth.month, birth.day))
                if not 18 <= age < 65:
                    raise ValueError("Successor outside the prepared cohort")
            votes = result["Ballots"]
            if (not votes or len({b["VoterId"] for b in votes}) != len(votes)
                    or any(b["Weight"] <= 0 or b["ChoiceId"] not in candidates for b in votes)):
                raise ValueError("Invalid electorate")
            totals = {c: sum(b["Weight"] for b in votes if b["ChoiceId"] == c) for c in candidates}
            if totals[result["LeaderId"]] != max(totals.values()):
                raise ValueError("The winner lacked the necessary votes")
        print(f"Y{year} retired={len(retired)} contested={len(reviews)} records={len(rows)}")
    if not retired or not reviews:
        raise ValueError("This route did not exercise competing successors")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    check(parser.parse_args().folder)
