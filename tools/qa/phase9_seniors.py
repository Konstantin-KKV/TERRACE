"""Check repeated road careers against earlier role runs and the actual paid handover."""
import argparse
import csv
import gzip
from datetime import date
from pathlib import Path

from phase9_office import measure
from phase9_regional_budget import read, require, verify


def audit_service(group, person, log, bids, plans):
    def events(kind):
        return [e for e in log if e["Type"] == kind and group in e["RelatedEntityIds"]]

    steps = events("NpcLeaderSteppedBack")
    if not steps:
        return None
    require(len(steps) == 1, "review additional generations separately")
    mentor = steps[0]["RelatedEntityIds"][0]
    day = steps[0]["Date"]
    changes = [e for e in events("LeadershipSuccession") if e["Date"] == day]
    require(len(changes) == 1, "missing or repeated succession")
    pupil = changes[0]["RelatedEntityIds"][0]
    require(len({pupil, mentor, person}) == 3, "personal consent or self-appointment")
    bids = [b for b in bids if b["CharacterId"] == pupil and b["OrganizationId"] == group]
    require(len(bids) == 1 and bids[0].get("NominatedByNpc") and bids[0]["AdmittedBy"] == 0
            and bids[0]["Recommendation"]["CharacterId"] == mentor, "unearned recommendation")
    meetings = [e for e in events("NpcNewcomerIntroduced") if e["RelatedEntityIds"][:3] == [group, mentor, pupil]]
    service = [e for e in events("NpcSupporterMatchdayDuty")
               if e["RelatedEntityIds"][:3] == [pupil, mentor, group] and e["Date"] <= day]
    require(len(meetings) == len(service) == 2, "wrong meetings or shifts")
    require(meetings[0]["Date"] < meetings[1]["Date"] < bids[0]["NominatedOn"] < bids[0]["ResolvedOn"]
            < service[0]["Date"] < service[1]["Date"] <= day, "wrong training order")
    for e in meetings + service:
        match = plans[e["RelatedEntityIds"][3]]
        signed = match["Outcome"]["AttendeeIds"]
        require(match["Cost"] > 0 and match["Outcome"]["ResolvedOn"] == e["Date"] and mentor in signed
                and ((e in service and pupil in signed) or (e in meetings and match["Venue"] == 0 and pupil not in signed)),
                "unpaid or missing participant")
    require(any(e["RelatedEntityIds"][:3] == [pupil, mentor, group] and service[-1]["Id"] in e["RelatedEntityIds"]
                and e["Date"] == service[-1]["Date"] for e in events("NpcSupporterRoleEarned")), "unproven role")
    return day, mentor, pupil


def snapshot(folder, census, horizon, label):
    row = verify(folder, horizon)
    path = folder / f"year-{horizon}.json"
    s = read(gzip.decompress(path.read_bytes()))
    circuit = census / row["country"]
    roll = read((circuit / "starts.json").read_bytes())
    require(row["seed"] == roll["seed"] == 2026 and row["route"] == "road", "wrong campaign")
    if horizon <= 10:
        require(path.read_bytes() == (circuit / "member" / path.name).read_bytes(), "changed first decade")
    status = measure(roll, s)
    g = s["CircuitOrigin"]["Group"]
    actor = row["person"]
    group = next(o for o in s["Organizations"] if o["Id"] == g)
    require(group["Members"][actor] == 3 and not any(e["Type"] == "LeadershipSuccession" and
            e["RelatedEntityIds"][:2] == [actor, g] for e in s["History"]), "silent player moved to office")
    people = {c["Id"]: c for c in s["Characters"]}
    plans = {p["FixtureId"]: p for p in s["MatchdayPlans"] if p["OrganizationId"] == g and p["Outcome"] and p["Cost"] > 0}
    result = audit_service(g, actor, s["History"], s["MembershipCandidacies"], plans)
    if result:
        handover, mentor, pupil = result
        require(people[mentor]["SteppedBackOn"] == handover and group["Members"][mentor] == 5
                and pupil == group["LeaderId"], "lost role on reload")
    chair = people[group["LeaderId"]]
    end = date.fromisoformat(row["date"])
    born = date.fromisoformat(chair["BirthDate"])
    age = end.year - born.year - ((end.month, end.day) < (born.month, born.day))
    return dict(sample=label, **{k: row[k] for k in ("country", "slot", "seed", "target", "date", "cashEnd",
                "home", "away", "admitted", "shared", "periods", "underpaid", "digest")},
                office=chair["Name"], age=age, changes=status["own_changes"],
                sponsored=result[0] if result else "", regulars=sum(1 <= v <= 5 for v in group["Members"].values()),
                treasury=group["Cash"], confirmed=len(plans), attendees=sum(len(p["Outcome"]["AttendeeIds"]) for p in plans.values()))


def sample(census, quarter, first, second):
    for slot in (101, 301, 201):
        key = f"{slot}-2026-road"
        for y in (1, 5, 10, 25):
            yield snapshot(quarter / key, census, y, "quarter")
            if slot != 201:
                name = f"year-{y}.json"
                require((quarter / key / name).read_bytes() == (first / key / name).read_bytes(), "changed control")
        if slot != 201:
            for label, root in (("before", first), ("after", second)):
                for y in (1, 5, 10, 25, 50):
                    yield snapshot(root / key, census, y, label)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    for name in ("census", "quarter", "before", "after", "csv"):
        cli.add_argument(name, type=Path)
    args = cli.parse_args()
    rows = list(sample(args.census, args.quarter, args.before, args.after))
    with args.csv.open("x") as f:
        writer = csv.DictWriter(f, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    print("Regional endpoints", len(rows))
