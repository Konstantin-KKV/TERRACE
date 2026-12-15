"""Cross-check matched recovery and service decisions against dated artifacts."""
import csv
import gzip
import json
import sys
from pathlib import Path

from phase71_campaigns import SEEDS, YEARS


def read(directory, policy, year):
    return json.loads(gzip.decompress((directory / f"{policy}-{year}.json").read_bytes()))


def audit(base, policy, seed, branch):
    origin = base / "final" / f"seed{seed}" / policy
    folder = origin if branch == "print" else base / "branches" / f"{seed}-{policy}-{branch}"
    if branch != "print":
        assert (folder / f"{policy}-5.json").read_bytes() == (origin / f"{policy}-5.json").read_bytes()
    assert (folder / f"{policy}-50.json").read_bytes() == (folder / "reload.json").read_bytes()
    for year in YEARS:
        data = read(folder, policy, year)
        owner = data["SelectedOrganizationId"]
        group = next(o for o in data["Organizations"] if o["Id"] == owner)
        offers = [e for e in data["TriggeredEvents"] if e["DefinitionId"] == "group-service-v1"
                  and e["OrganizationId"] == owner]
        records = [e for e in data["History"] if e["RestrictedTo"] == [owner]]
        lessons = [e for e in records if e["Type"] == "ServiceTaught"]
        books = [e for e in records if e["Type"] == "ServicePrinted"]
        charged = {t["Id"]: t["Amount"] for t in data["Transactions"]
                   if t["Source"] == owner and t["Category"] == "Anniversary print"}
        assert charged == {b["RelatedEntityIds"][3]: -45 for b in books}
        assert len(lessons) == sum(e.get("SelectedChoiceId") == "pass-the-work" for e in offers)
        assert len(books) == sum(e.get("SelectedChoiceId") == "anniversary-print" for e in offers)
        if branch != "print":
            assert not books
        if branch != "teach":
            assert not lessons
        plans = [p for p in data["MatchdayPlans"] if p["OrganizationId"] == owner and p.get("Outcome")]
        yield [seed, policy, branch, year, group["Cash"], len(plans),
               sum(len(p["Outcome"]["AttendeeIds"]) for p in plans), len(offers), len(books), len(lessons),
               sum(e.get("SelectedChoiceId") == "leave-in-records" for e in offers)]


def main(base):
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow("seed policy response years cash paid_plans visits offers prints taught declined".split())
    for seed in SEEDS:
        start = base / "final" / f"seed{seed}"
        for year in [1, 5]:
            assert (start / "neglect" / f"neglect-{year}.json").read_bytes() == (
                start / "rebuild" / f"rebuild-{year}.json").read_bytes()
        for policy in ["expansion", "rebuild"]:
            for mode in ["print", "teach", "decline"]:
                writer.writerows(audit(base, policy, seed, mode))


if __name__ == "__main__":
    main(Path(sys.argv[1]))
