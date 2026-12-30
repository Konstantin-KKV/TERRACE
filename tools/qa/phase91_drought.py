"""Separate seasons without a new prompt from inactivity, vacancies and handovers."""
import argparse
from collections import Counter
import csv
import gzip
from hashlib import sha256
import json
from pathlib import Path

from phase72_results import season

CONTROL = Path(__file__).resolve().parents[2] / "docs/qa/PHASE_9_1_STRATEGIES.csv"


def longest(indices):
    result, start = 0, None
    for year in sorted(indices):
        if year-1 not in indices:
            first = year
        if year-first+1 > result:
            result, start = year-first+1, first
    return result, start


def activity(world, owner, years):
    # Keep the numerator and season boundaries of the existing group-horizon check.
    active = {season(p["Outcome"]["ResolvedOn"]) for p in world["MatchdayPlans"]
              if p["OrganizationId"] == owner and p.get("Outcome") and p["Outcome"]["AttendeeIds"]}
    active.update(season(i["PublishedOn"]) for i in world.get("FanzineIssues", [])
                  if i["OrganizationId"]["Value"] == owner)
    active.update(season(e["Outcome"]["Date"]) for e in world["CommunityEvents"]
                  if e["OrganizationId"] == owner and e.get("Outcome") and e["Outcome"]["Result"] == 1)
    shown = {c["Outcome"]["HistoryId"] for c in world["Choreographies"]
             if c["OrganizationId"] == owner and c.get("Outcome") and c["Outcome"]["Result"] > 0}
    history = [h for h in world["History"] if owner in h["RelatedEntityIds"]]
    active.update(season(h["Date"]) for h in history if h["Id"] in shown or h["Type"] == "MuseumExhibitionOpened")
    events = [e for e in world["TriggeredEvents"] if e["OrganizationId"] == owner]
    triggered = {season(e["TriggeredOn"]) for e in events}
    completed = set(range(years))
    active &= completed
    quiet = active - triggered
    span, start = longest(quiet)
    records = Counter(e["Type"] for e in history)
    activity_years = {season(e["Date"]) for e in history}
    return dict(active=len(active), quiet_active=len(quiet), longest_active_quiet=span,
                starts_july=2026+start if span else "", through_june=2026+start+span if span else "",
                longest_no_prompt=longest(completed-triggered)[0], quiet_with_history=len(quiet & activity_years),
                unresolved_at_end=sum(not e.get("ResolvedOn") for e in events),
                crises=records["LeadershipCrisisDetected"],
                renewals=sum(e.get("SelectedChoiceId") == "renew-confidence" for e in events),
                vacancies=records["LeadershipVacated"], successions=records["LeadershipSuccession"],
                elder_handoffs=records["RotaElder"], retirements=records["RotaRetired"],
                stepped_back=records["NpcLeaderSteppedBack"])


def audit(root):
    with CONTROL.open(encoding="utf-8") as f:
        ends = [r for r in csv.DictReader(f) if r["year"] == "50"]
    if len(ends) != 32 or len({(e["policy"], e["seed"]) for e in ends}) != len(ends):
        raise ValueError("Expected 32 distinct final campaigns")
    for r in ends:
        seed, policy = r["seed"], r["policy"]
        folder = root / ("seed"+seed) / policy
        raw = (folder / (policy+"-50.json")).read_bytes()
        if sha256(raw).hexdigest() != r["sha256"] or raw != (folder / "reload.json").read_bytes():
            raise ValueError(f"Unmatched endpoint {folder}")
        world = json.loads(gzip.decompress(raw))
        if world["CurrentDate"] != "2076-07-01" or str(world["RandomSeed"]) != seed:
            raise ValueError(f"Unexpected date or seed {folder}")
        primary = world["SelectedOrganizationId"]
        if len(world["Organizations"]) != 2 or sum(o["Id"] == primary for o in world["Organizations"]) != 1:
            raise ValueError(f"Unexpected composition {folder}")
        for group in world["Organizations"]:
            owner = group["Id"]
            stats = activity(world, owner, 50)
            if owner == primary and any(int(r[k]) != stats[k] for k in ("quiet_active", "successions", "retirements")):
                raise ValueError(f"Earlier accounting differs {folder}")
            yield dict(seed=seed, policy=policy, role="selected" if owner == primary else "other",
                       leader=group.get("LeaderId"), **stats, sha256=r["sha256"])


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("root", type=Path)
    cli.add_argument("out", type=Path)
    args = cli.parse_args()
    rows = list(audit(args.root))
    with args.out.open("x", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0].keys(), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    for role in ("selected", "other"):
        subset = [r for r in rows if r["role"] == role]
        print(role, len(subset), "longest active spell", max(r["longest_active_quiet"] for r in subset),
              "succession counts", dict(Counter(r["successions"] for r in subset)))
