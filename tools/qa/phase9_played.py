"""Compare isolated bilingual pilot campaigns without mistaking authored labels for gameplay."""
import argparse
import hashlib
import json
from pathlib import Path
from uuid import UUID


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def comparable(game, titles):
    # The route authors exactly one named design. Every fresh cut receives a
    # random editor UUID. Preserve first-use order and all references, including
    # reuse across revisions. Leave every other identifier and field intact.
    design, = game["StandDesigns"]
    name = design["Name"]
    require(name in titles, "unexpected authored title")
    ids = {}
    for revision in design["Revisions"]:
        seen = set()
        for layer in revision["Layers"]:
            key = layer["LayerId"]
            require(str(UUID(key)) == key and key not in seen, "missing or duplicate layer identity")
            seen.add(key)
            ids.setdefault(key, f"@cut-{len(ids)}")
    require(ids, "no authored layers")
    data = json.dumps(game, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
    require("@cut-" not in data and "@art-title" not in data, "ambiguous editor aliases")
    data = data.replace(name, "@art-title")
    for value, alias in ids.items():
        data = data.replace(value, alias)
    return hashlib.sha256(data.encode()).hexdigest()


def group(game):
    motion, = game["PolicyDisputes"]
    order, = game["Choreographies"]
    work, = game["StandDesigns"]
    revision, = work["Revisions"]
    result = order["Outcome"]
    history = {event["Id"]: event for event in game["History"]}
    require(len(history) == len(game["History"]), "duplicate event")
    settlement = history[motion["SettledHistoryId"]]
    require(motion["PolicyId"] == "club-funded-materials" and motion["Status"] == 1
            and motion["SettledOn"] == order["ConfirmedOn"] == settlement["Date"]
            and motion["OrganizationId"] == order["OrganizationId"]
            and settlement["Type"] == "PolicySettled" and motion["Id"] in settlement["RelatedEntityIds"],
            "unrelated or unresolved motion")
    require(order["Design"]["DesignId"] == work["Id"] and order["Design"]["Revision"] == revision["Number"] == 1
            and revision["SectorId"] == order["Design"]["SectorId"] == "home-centre", "wrong print")
    payment, = (t for t in game["Transactions"] if t["Id"] == order["TransactionId"])
    require(payment["Amount"] == -order["Cost"] == -66 and payment["Source"] == order["OrganizationId"]
            and payment["Category"] == "Choreography" and payment["Date"] == order["ConfirmedOn"],
            "wrong debit")
    for proof, kind, day, extra in [
            (order["ConfirmationHistoryId"], "ChoreographyConfirmed", order["ConfirmedOn"], payment["Id"]),
            (result["HistoryId"], "ChoreographyOutcome", result["ResolvedOn"], work["Id"])]:
        row = history[proof]
        require(row["Date"] == day and row["Type"] == kind and
                {order["Id"], order["FixtureId"], order["OrganizationId"], extra} <= set(row["RelatedEntityIds"]),
                "disconnected confirmation or outcome")
    people = result["OrganizerParticipantIds"] + result["PartnerParticipantIds"]
    require(result["ResolvedOn"] == game["CurrentDate"] == "2026-07-10" and result["Result"] == 1 and
            len(people) == len(set(people)) == 2 and order["MinimumParticipants"] == 3 and result["Quality"] == 33,
            "different deployment")
    return comparable(game, ("Mill Gate Colours", "Цвета заводских ворот"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    folder = parser.parse_args().root
    receipts = []
    for locale in ("ru", "en"):
        for suffix, mark in [("", "TERRACE DISPLAY CHAIN PASS"), ("-reload", "GODOT E03 RESTART PASS")]:
            log = (folder / (locale + suffix) / "run.log").read_text()
            require(mark in log and "ERROR:" not in log and "Unhandled exception" not in log, "incomplete native journey")
        path = folder / locale / "paid.json"
        receipts.append(group(json.loads(path.read_bytes())))
        print(locale, hashlib.sha256(path.read_bytes()).hexdigest())
    require(len(set(receipts)) == 1, "bilingual results differ")
    print("S01 group parity", receipts[0])
