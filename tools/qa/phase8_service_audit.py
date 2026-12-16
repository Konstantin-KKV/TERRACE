"""Audit two sets of generated career-horizon slots. See PHASE_8_GROUP_SERVICE.md."""
from collections import Counter
import csv
import gzip
from hashlib import sha256
import json
from pathlib import Path
import sys


if not __debug__:
    raise RuntimeError("Run without -O so that the audit checks apply.")

SERVICE = "group-service-v1"
YEARS = (1, 5, 10, 25, 50)
PRINT = "anniversary-print"
KEEP = "leave-in-records"


def audit_service(data):
    events = [e for e in data["TriggeredEvents"] if e["DefinitionId"] == SERVICE]
    index = {h["Id"]: h for h in data["History"]}
    paid = {t["Id"]: t for t in data["Transactions"] if t["Category"] == "Anniversary print"}
    receipts = {h["RelatedEntityIds"][0]: h for h in data["History"] if h["Type"] == "ServicePrinted"}
    assert len(receipts) == len(paid)
    assert not any(h["Type"] == "ServiceTaught" for h in data["History"])
    seen = set()
    for event in events:
        owner = event["OrganizationId"]
        proof = index[event["TriggeringHistoryId"]]
        date = event["TriggeredOn"]
        assert event["ResolvedOn"] == date and not event["EligibleCharacterIds"]
        assert proof["RestrictedTo"] == [owner] and proof["Type"] == "ServiceMilestone"
        assert proof["RelatedEntityIds"][0] == owner and proof["Date"] == date
        records = [index[k] for k in proof["RelatedEntityIds"][1:]]
        years = len(records)
        assert years in (10, 25, 40, 50) and (owner, years) not in seen
        seen.add((owner, years))
        assert years == len({r["Date"][:4] for r in records}) and records[-1]["Date"] == date
        assert all(owner in r["RelatedEntityIds"] for r in records)
        key = [event["Id"], owner, proof["Id"]]
        votes = [h for h in index.values() if h["RelatedEntityIds"] == key]
        assert [h["Type"] for h in votes] == ["EventTriggered", "EventResolved"]
        assert all(h["RestrictedTo"] == [owner] and h["Date"] == date for h in votes)
        if event["SelectedChoiceId"] == PRINT:
            receipt = receipts.pop(event["Id"])
            assert receipt["RestrictedTo"] == [owner] and receipt["RelatedEntityIds"][:-1] == key
            debit = paid.pop(receipt["RelatedEntityIds"][-1])
            assert debit["Amount"] == -45 and debit["Source"] == owner and debit["Date"] == date
        else:
            assert event["SelectedChoiceId"] == KEEP and event["Id"] not in receipts
    assert not receipts and not paid


def inspect(root, arm, route, seed, year):
    name = f"{route}-{seed}"
    trace = (root / f"{name}.log").read_text()
    assert "CAREER HORIZON PASS" in trace and trace.count("reload=identical") == len(YEARS)
    slot = root / name / f"{route}-{year}.json"
    digest = sha256(slot.read_bytes()).hexdigest()
    assert f"sha256={digest}" in trace
    with gzip.open(slot) as fp:
        data = json.load(fp)
    assert data["RandomSeed"] == seed and data["CurrentDate"] == f"{2026 + year}-07-01"
    audit_service(data)
    owner = data["SelectedOrganizationId"]
    actor = data["PersonalCareer"]["CharacterId"]
    cash = next(g["Cash"] for g in data["Organizations"] if g["Id"] == owner)
    start = f"{2026 + max(0, year - 5)}-07-01"
    stop = data["CurrentDate"]
    recent = [e for e in data["TriggeredEvents"] if start <= e["TriggeredOn"] < stop]
    own = [e for e in recent if e["OrganizationId"] == owner]
    scope = lambda e: "own" if e["OrganizationId"] == owner else "peer"
    counts = Counter((scope(e), e["SelectedChoiceId"]) for e in recent if e["DefinitionId"] == SERVICE)
    lifetime = Counter((scope(e), e["SelectedChoiceId"]) for e in data["TriggeredEvents"] if e["DefinitionId"] == SERVICE)
    personal = Counter(h["Type"] for h in data["History"] if start <= h["Date"] < stop)
    # Include the longest uninterrupted quiet spell in all completed years.
    quiet = longest = 0
    dates = [e["TriggeredOn"] for e in data["TriggeredEvents"] if e["OrganizationId"] == owner]
    for opening in range(2026, 2026 + year):
        active = any(f"{opening}-07-01" <= day < f"{opening + 1}-07-01" for day in dates)
        quiet = 0 if active else quiet + 1
        longest = max(longest, quiet)
    assert cash >= 0
    return dict(arm=arm, route=route, seed=seed, year=year, start=start, until_exclusive=stop,
                own_events=len(own), own_print=counts["own", PRINT], own_keep=counts["own", KEEP],
                peer_events=len(recent)-len(own), peer_print=counts["peer", PRINT], peer_keep=counts["peer", KEEP],
                private_invitations=personal["TeachingReferral"], taught=personal["TeachingReferralAnswered"],
                passed=personal["TeachingReferralDeclined"], cash=cash, own_spent_total=45*lifetime["own", PRINT],
                peer_spent_total=45*lifetime["peer", PRINT], longest_quiet=longest,
                own_adopted_total=lifetime["own", PRINT], own_declined_total=lifetime["own", KEEP],
                sha256=digest), (owner, actor)


def report(before, after):
    for route in ("press", "historian", "specialist"):
        for seed in (99, 2026):
            for year in YEARS:
                control, who = inspect(before, "before", route, seed, year)
                current, now = inspect(after, "after", route, seed, year)
                assert who == now
                # Both histories must agree exactly before the first documented threshold.
                if year < 10:
                    assert control["sha256"] == current["sha256"]
                yield control
                yield current


if __name__ == "__main__":
    rows = list(report(Path(sys.argv[1]), Path(sys.argv[2])))
    writer = csv.DictWriter(sys.stdout, fieldnames=rows[0].keys(), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)
