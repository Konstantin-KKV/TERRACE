"""Compare two complete two-seed council cohorts, using real 1/5/10/25/50-year receipts."""
import argparse
import gzip
import json
from pathlib import Path

from phase71_results import require
from phase72_campaigns import PAIR
from phase72_results import season, trajectory


def summary(root, seed, policy):
    folder = root / f"seed{seed}" / policy
    rows = list(trajectory(folder, root.name))
    with gzip.open(rows[-1]["evidence"]) as slot:
        state = json.load(slot)
    owner = state["SelectedOrganizationId"]
    decisions = [e for e in state["TriggeredEvents"] if e["OrganizationId"] == owner]
    opportunities = sorted(set(season(e["TriggeredOn"]) for e in decisions))
    between = [-1, *opportunities, 50]
    final = rows[-1]
    require(final["active_seasons"] == 50, "An inactive year would break this quiet-season calculation.")
    final["longest"] = max(b-a-1 for a, b in zip(between, between[1:]))
    final["late"] = len([e for e in decisions if 40 <= season(e["TriggeredOn"]) < 50])
    final["follow"] = [(e["TriggeredOn"], e["SelectedChoiceId"]) for e in decisions
                       if e["DefinitionId"] in ("stand-apprentice-v1", "stand-apprentice-review-v1")]
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    args = parser.parse_args()
    require(args.before.resolve() != args.after.resolve(), "Use two independent runs")
    fields = ("quiet_active", "longest", "late", "recent_events", "event_kinds", "events", "registered",
              "admissions", "cash", "attendance", "community", "publications")
    print("seed policy", *fields, "handover votes")
    for seed in PAIR:
        for policy in ("creative", "community", "conservative", "expansion"):
            before, after = [summary(root, seed, policy) for root in (args.before, args.after)]
            for a, b in zip(before, after):
                if a["year"] < 50 or policy == "expansion":
                    require(a["sha256"] == b["sha256"], f"Unrelated checkpoint changed {a['evidence']}")
            a, b = before[-1], after[-1]
            require(not a["follow"], "Baseline already contains handover votes")
            if policy != "expansion":
                require([choice for _, choice in b["follow"]] == ["teach-and-follow", "open-candidacy"],
                        "Both player choices were expected under this first-offered policy")
            print(seed, policy, *(str(a[f]) if a[f] == b[f] else f"{a[f]}->{b[f]}" for f in fields), b["follow"])


if __name__ == "__main__":
    main()
