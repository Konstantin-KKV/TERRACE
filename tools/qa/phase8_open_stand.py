"""Audit admission and mentor opportunities in matched, unedited 50-year careers."""
import argparse
import csv
from collections import Counter, defaultdict
from datetime import date
import json
from pathlib import Path


def require(condition, message):
    if not condition:
        raise ValueError(message)


def measure(folder, seed, version):
    source = folder / f"council-{seed}.json"
    world = json.loads(source.read_text())
    require(world["RandomSeed"] == seed and world["CurrentDate"] == "2076-07-01", source)
    groups = {g["Id"]: g for g in world["Organizations"]
              if g["Name"] in ("Railway Terrace Group", "North Stand Collective")}
    require(len(groups) == 2, "wrong councils")
    bookings = defaultdict(dict)
    transactions = {item["Id"]: item for item in world["Transactions"]}
    for plan in world["MatchdayPlans"]:
        group = plan["OrganizationId"]
        if group not in groups or plan["Venue"] or not (plan.get("Outcome") or {}).get("AttendeeIds"):
            continue
        debit = transactions[plan["TransactionId"]]
        require(not plan.get("Cancellation") and plan["Cost"] > 0 and
                debit["Source"] == group and debit["Amount"] == -plan["Cost"], "unpaid visit")
        pair = bookings[plan["FixtureId"]]
        require(group not in pair, "duplicate home booking")
        pair[group] = plan
    visits = defaultdict(list)
    for paper in world["History"]:
        if paper["Type"] != "NpcNewcomerIntroduced":
            continue
        group, host, guest, fixture, _ = paper["RelatedEntityIds"]
        trip = bookings[fixture][group]["Outcome"]
        require(paper["Date"] == trip["ResolvedOn"] and host in trip["AttendeeIds"]
                and guest not in trip["AttendeeIds"], "invalid meeting")
        visits[group, guest].append((paper["Date"], host, paper["Id"]))
    bids = {item["NominationHistoryId"]: item for item in world["MembershipCandidacies"]
            if item.get("NominatedByNpc") and item.get("AdmittedBy") is not None}
    decisions = Counter()
    held = set()
    for note in world["History"]:
        if not note["Type"].startswith("ClubInvitation"):
            continue
        guest, first, second, *tail = note["RelatedEntityIds"]
        require({first, second} == set(groups) and note["RestrictedTo"] == [first, second], "wrong audience")
        if note["Type"] == "ClubInvitationsDeferred":
            require(guest not in held and not tail, "repeated deferral")
            held.add(guest)
            continue
        bid = bids[tail[0]]
        require(bid["CharacterId"] == guest and bid["OrganizationId"] == first and
                bid["NominatedOn"] == note["Date"], "misdirected invitation")
        decisions[first, note["Type"]] += 1
        if note["Type"] == "ClubInvitationFollowUp":
            pair = sorted(visits[first, guest])
            other = sorted(visits[second, guest])
            require(len(pair) == len(other) == 2 and pair[1][0] > other[1][0] and
                    pair[0][1] == pair[1][1] == bid["Recommendation"]["CharacterId"] and
                    pair[1][2] == tail[1], "wrong return")
            age = date.fromisoformat(note["Date"]) - date.fromisoformat(pair[1][0])
            require(0 < age.days <= 365, "expired meeting")
    shared = [pair for pair in bookings.values() if len(pair) == 2]
    for group, org in groups.items():
        signed = [item for item in bids.values() if item["OrganizationId"] == group]
        seasons = sorted({int(item["ResolvedOn"][:4]) for item in signed})
        breaks = [end - start - 1 for start, end in zip([2026, *seasons], [*seasons, 2076])]
        met = {g for k, g in visits if k == group}
        other = {g for k, g in visits if k != group}
        yield dict(version=version, seed=seed, group=org["Name"], shared_games=len(shared),
                   first_plan=sum(min(pair, key=lambda g: pair[g]["Id"]) == group for pair in shared),
                   solo_games=sum(len(pair) == 1 and group in pair for pair in bookings.values()),
                   guests=len(met), exclusive=len(met - other), deferrals=len(held),
                   attendance=decisions[group, "ClubInvitationAttendance"],
                   direct=decisions[group, "ClubInvitationFollowUp"],
                   contact=decisions[group, "ClubInvitationContact"],
                   admitted=len(signed), longest_gap=max(breaks), cash=org["Cash"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    rows = [row for version in ("before", "after") for seed in (17, 99, 2026)
            for row in measure(getattr(args, version), seed, version)]
    require(sum(row["direct"] for row in rows if row["version"] == "after") > 0, "no direct invitations")
    with args.output.open("x", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0].keys(), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


if __name__ == "__main__":
    main()
