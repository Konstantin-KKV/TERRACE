"""Cross-check signed copies, order history and restored pilot campaigns."""
import argparse
import csv
import gzip
import hashlib
import json
from datetime import date
from decimal import Decimal
from pathlib import Path


def require(condition, label):
    if not condition:
        raise ValueError(label)


def audit(state):
    career = state["PersonalCareer"]
    editor = career["CharacterId"]["Value"]
    owner = state["SelectedOrganizationId"]
    issues = {i["Id"]["Value"]: i for i in state["FanzineIssues"] if i.get("EditorId", {}).get("Value") == editor}
    payments = {t["Id"]: t for t in state["Transactions"]}
    history = {h["Id"]: h for h in state["History"]}
    stamps = {s["HistoryId"]: s for s in state["PassportStamps"] if s["CharacterId"] == editor}
    duties = {d["Record"]["Value"]: d for d in career["Duties"]}
    plans = {p["FixtureId"]: p for p in state["MatchdayPlans"] if p["OrganizationId"] == owner
             and p.get("Outcome") and p["Cost"] > 0}
    fixtures = {f["Id"]: f for f in state["Fixtures"]}
    handed, released, sold = {}, {}, set()
    for key, issue in issues.items():
        charge = payments[issue["TransactionId"]]
        require(charge["Source"] == owner and charge["Category"] == "Fanzine printing"
                and charge["Amount"] == -issue["Cost"] and charge["Date"] == issue["PublishedOn"]
                and charge["Id"] not in sold, "edition or duplicate payment")
        sold.add(charge["Id"])
        game = (issue.get("Handout") or {}).get("Value")
        released[key] = fixtures[game]["Date"] if game else issue["PublishedOn"]
        party = plans[game]["Outcome"]["AttendeeIds"] if game in plans else []
        handed[key] = [reader for reader in dict.fromkeys(party) if reader != editor][:issue["Copies"]]
    require(len(sold) == len(issues), "printing ledger")
    used, encounters, contacts, bodies = set(), set(), {}, set()
    for row in career["Commitments"]:
        if not (copy := row.get("Copy")):
            continue
        key = copy["Issue"]["Value"]
        issue = issues[key]
        source = duties[copy["Duty"]["Value"]]
        require(source["Group"]["Value"] == owner and source["Subject"] == key and
                source["Day"] == issue["PublishedOn"] and source["Kind"] == 1, "wrong editor duty")
        reader = row["Counterpart"]["Value"]
        day = date.fromisoformat(row["On"])
        require(row["Hours"] == 2 and row["Kind"] == 0 and reader != editor and key not in used
                and reader not in handed[key] and len(handed[key]) < issue["Copies"]
                and 0 < (day - date.fromisoformat(released[key])).days <= 90, "expired or duplicated")
        event = history[row["RecordId"]["Value"]]
        require(event["Date"] == row["On"] and event["RestrictedTo"] == [] and
                event["RelatedEntityIds"] == [editor, owner, reader] and
                event["Type"] == "CareerCommitment" and event["Id"] not in encounters, "private receipt")
        body = (reader, " ".join(issue["Text"].casefold().split()))
        require(body not in bodies, "repeated article")
        if reader in contacts:
            stamp = stamps[copy["Visit"]["Value"]]
            visit = date.fromisoformat(stamp["Date"])
            require((day - contacts[reader]).days >= 90 and visit > contacts[reader] and
                    0 < (date.fromisoformat(issue["PublishedOn"]) - visit).days <= 28, "unearned return")
        else:
            require(not copy.get("Visit"), "unexpected first source")
        contacts[reader] = day
        encounters.add(event["Id"])
        used.add(key)
        bodies.add(body)
    require(encounters == {h["Id"] for h in history.values() if h["Type"] == "CareerCommitment"
                           and h["Description"].startswith("Editor's copy / ")}, "orphan conversation")
    balance = sum(t["Amount"] for t in payments.values() if editor in (t["Source"], t["Destination"]))
    return dict(issues=len(issues), scheduled=sum(bool(i.get("Handout")) for i in issues.values()),
                match_copies=sum(map(len, handed.values())), private_copies=len(used), readers=len(contacts),
                returns=len(used)-len(contacts), hours=2*len(used), stamps=len(stamps),
                personal=balance, group=next(o["Cash"] for o in state["Organizations"] if o["Id"] == owner),
                family=career["FamilySupport"], health=career["Health"])


def compare(root):
    rows = []
    for seed in (99, 2026):
        for route in ("press", "press-reader", "press-notes"):
            folder = Path(f"{root}-{seed}-{route}")
            log = Path(str(folder) + ".log").read_text()
            require(log.count("CAREER HORIZON PASS") == 1 and log.count("reload=identical") == 3, folder)
            past = []
            for year in (1, 5, 10):
                data = (folder / f"{route}-{year}.json").read_bytes()
                sha = hashlib.sha256(data).hexdigest()
                require(f"reload=identical bytes={len(data)} sha256={sha}" in log, "reload")
                state = json.loads(gzip.decompress(data), parse_float=Decimal)
                require(state["CurrentDate"] == f"{2026+year}-07-01" and state["History"][:len(past)] == past,
                        "date or changed prior history")
                past = state["History"]
                row = audit(state)
                rows.append(dict(seed=seed, route=route, years=year, **row, sha256=sha))
            require(data == (folder / "reload.json").read_bytes(), "round trip")
            if route == "press":
                require(row["private_copies"] == 0, "automatic sharing")
            elif route == "press-reader":
                require(row["private_copies"] == 1, "reprint")
            else:
                require(row["returns"] > 0, "no reader came back")
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prefix")
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    runs = compare(args.prefix)
    with args.output.open("x", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=runs[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(runs)
    print(f"{len(runs)} restored campaign samples")
