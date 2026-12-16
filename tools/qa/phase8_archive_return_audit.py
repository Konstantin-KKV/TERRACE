"""Reconcile four real 50-year horizon arms, including the no-intervention controls."""
import csv
import gzip
import json
import sys
from collections import Counter
from hashlib import sha256
from pathlib import Path


def load(root, route, year):
    stem = f"{route}-99"
    log = (root / f"{stem}.log").read_text()
    slot = root / stem / f"{route}-{year}.json"
    digest = sha256(slot.read_bytes()).hexdigest()
    assert "CAREER HORIZON PASS" in log and log.count("reload=identical") == 5
    assert f"sha256={digest}" in log
    with gzip.open(slot) as fp:
        data = json.load(fp)
    assert data["RandomSeed"] == 99 and data["CurrentDate"] == f"{2026 + year}-07-01"
    return data, digest


def compare(before, observe, sign, decline):
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow(["route", "arm", "year", "requests", "signed", "declined", "recent_teaching",
                     "recent_stamps", "recent_group_events", "keepsakes", "sha256"])
    for route in ["historian", "press", "specialist"]:
        arms = {"before": before, "observe": observe}
        if route == "historian":
            arms.update(sign=sign, decline=decline)
        for year in [1, 5, 10, 25, 50]:
            for arm, root in arms.items():
                world, digest = load(root, route, year)
                history = world["History"]
                player = world["PersonalCareer"]
                owner = world["SelectedOrganizationId"]
                actor = player["CharacterId"]["Value"]
                requests = [h for h in history if h["Type"].startswith("ArchiveReturn")]
                counts = Counter(h["Type"] for h in requests)
                start = f"{2026 + max(0, year - 5)}-07-01"
                recent = sum(h["Type"] == "TeachingReferral" and h["Date"] >= start for h in history)
                visits = sum(s["CharacterId"] == actor and s["Date"] >= start for s in world["PassportStamps"])
                agendas = sum(e["OrganizationId"] == owner and e["TriggeredOn"] >= start for e in world["TriggeredEvents"])
                writer.writerow([route, arm, year, counts["ArchiveReturnRequested"], counts["ArchiveReturnSigned"],
                                 counts["ArchiveReturnDeclined"], recent, visits, agendas,
                                 len(player.get("Keepsakes") or []), digest])
                if arm == "before":
                    assert not requests
                    baseline, control_sha = world, digest
                    continue
                if route != "historian" or year < 50:
                    assert digest == control_sha
                    continue
                assert counts["ArchiveReturnRequested"] == 1
                assert counts["ArchiveReturnSigned"] == int(arm == "sign")
                assert counts["ArchiveReturnDeclined"] == int(arm == "decline")
                assert requests[0]["Date"] == "2071-07-11" and requests[0]["RestrictedTo"] == []
                assert all(h["RelatedEntityIds"] == requests[0]["RelatedEntityIds"] for h in requests)
                if arm == "sign":
                    assert requests[-1]["RestrictedTo"] == [owner]
                    assert any(k["FiledOn"] == requests[-1]["Date"] for k in player["Keepsakes"])
                    assert not any("In my private book" in h["Description"] for h in history)
                    continue
                assert all(h["RestrictedTo"] == [] for h in requests)
                world["History"] = [h for h in history if h not in requests]
                assert world == baseline


if __name__ == "__main__":
    if not __debug__ or len(sys.argv) != 5:
        raise SystemExit("Run with assertions enabled and directories BEFORE OBSERVE SIGN DECLINE")
    compare(*map(Path, sys.argv[1:]))
