"""Reproduce the personal grid with the managed harness, or audit its recorded slots."""
import argparse
import concurrent.futures
import csv
from decimal import Decimal
import gzip
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import time

POLICIES = ("passive", "regular", "household", "specialist", "press", "historian", "comeback", "recovery", "council")
GRIDS = {"series": ([99, 2026], POLICIES, 50),
         "starts": ([1, 7, 17, 41, 123, 302, 999, 4096], ("press", "recovery"), 10)}


def run(task):
    dll, folder, seed, policy, horizon = task
    folder.mkdir(parents=True, exist_ok=True)
    observed = time.monotonic()
    with (folder / (policy + ".log")).open("x", encoding="utf-8") as log:
        subprocess.run(["dotnet", str(dll), "--career-horizon", str(horizon), str(seed), str(folder / policy), policy],
                       stdout=log, stderr=subprocess.STDOUT, check=True)
    (folder / (policy + ".seconds")).write_text(f"{time.monotonic()-observed:.4f}\n", encoding="ascii")


def audit(folder, seed, policy, horizon):
    lines = (folder / (policy + ".log")).read_text(encoding="utf-8")
    if "CAREER HORIZON PASS" not in lines:
        raise ValueError(f"{folder}/{policy} did not finish")
    elapsed = Decimal((folder / (policy + ".seconds")).read_text().strip())
    short = 0
    missed = Decimal(0)
    previous = 0
    for years in (1, 5, 10, 25, 50):
        if years > horizon:
            break
        slot = folder / policy / f"{policy}-{years}.json"
        data = slot.read_bytes()
        digest = hashlib.sha256(data).hexdigest()
        prefix = f"{policy} Y{previous+1}-{years} | "
        segment = "\n".join(line[len(prefix):] for line in lines.splitlines() if line.startswith(prefix))
        if f"reload=identical bytes={len(data)} sha256={digest}" not in segment:
            raise ValueError(f"{slot} does not match the saved reload receipt")
        world = json.loads(gzip.decompress(data), parse_float=Decimal)
        c = world["PersonalCareer"]
        actor = c["CharacterId"]["Value"]
        org = next(o for o in world["Organizations"] if o["Id"] == world["SelectedOrganizationId"])
        transactions = [t for t in world["Transactions"] if actor in (t["Source"], t["Destination"])]
        if len(set(t["Id"] for t in transactions)) != len(transactions):
            raise ValueError(f"duplicate personal charge in {slot}")
        opening, = [t["Amount"] for t in transactions if t["Category"] == "Personal: Starting savings"]
        income = sum(t["Amount"] for t in transactions if t["Amount"] > 0) - opening
        spent = -sum(t["Amount"] for t in transactions if t["Amount"] < 0)
        balance = opening + income - spent
        def costs(category):
            return -sum(t["Amount"] for t in transactions if t["Category"] == "Personal: " + category)
        shortfalls = re.search(r"shortWeeks=(\d+) unmet=([.\d]+)", segment)
        short += int(shortfalls[1])
        missed += Decimal(shortfalls[2])
        parts = {k: int(v) for k, v in re.findall(r"(\w+) = (\d+)", re.search(r"CareerRecognition \{(.+?)\}", segment)[1])}
        if (world["CurrentDate"] != f"{2026+years}-07-01" or balance != Decimal(re.search(r"savings=([.\d]+)", segment)[1])
                or c["Reputation"] != parts.pop("Total") or min(100,sum(parts.values())) != c["Reputation"]):
            raise ValueError(f"history/ledger mismatch in {slot}")
        stamps = [s for s in world["PassportStamps"] if s["CharacterId"] == actor]
        duties = c.get("Duties", [])
        work = c["Commitments"]
        trips = {d["Subject"] for d in duties if d["Kind"] == 0}
        worked = [p for p in world["MatchdayPlans"] if p["Id"] in trips and
                  (p.get("Outcome") or {}).get("AttendeeIds")]
        yield dict(series=folder.parent.name, seed=seed, policy=policy, year=years,
                   start=("regular","trainee","carer")[c.get("Opening",0)], opening=opening, income=income,
                   expenses=spent, disposable=income-costs("Household essentials")-costs("Home help")-costs("Member contribution"),
                   essentials=costs("Household essentials"), cover=costs("Home help"), dues=costs("Member contribution"),
                   cash=balance, short_weeks=short, unmet=missed, health=c["Health"], family=c["FamilySupport"],
                   job=c["Employment"], study=c["EducationSessions"], shared=sum(l["Kind"] == 0 for l in c.get("Leases",[])),
                   near=sum(l["Kind"] == 1 for l in c.get("Leases",[])), role=org["Members"].get(actor,-1),
                   leader=int(org["LeaderId"] == actor), stood=sum(e["Kind"] == 6 for e in work),
                   votes=sum(d["Kind"] == 4 for d in duties),
                   reputation=c["Reputation"], **{"credit_"+k.lower(): v for k,v in parts.items()},
                   trust_links=sum(r["IsKnown"] and r["To"] == actor and r["Trust"] >= 30 for r in world["Relationships"]),
                   stamps=len(stamps), grounds=len({(s["Ground"],s["City"]) for s in stamps}),
                   held_trips=len(worked), bookings=len(trips), issues=sum(d["Kind"] == 1 for d in duties),
                   hours_saved=sum((2,3)[d["Kind"]]-d["Hours"] for d in duties if d["Kind"] < 2),
                   history_notes=len(c.get("Keepsakes",[])), lessons=sum(e["Kind"] in (9,13,14) for e in work),
                   returns=sum(e["Kind"] == 11 for e in work), record_count=len(world["History"]),
                   bytes=len(data), total_seconds=elapsed, sha256=digest)
        previous = years


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("--run", type=Path, help="Harness DLL. Starts new series in a fresh root.")
    parser.add_argument("--workers", type=int, default=2)
    args = parser.parse_args()
    tasks = [(args.run,args.root / name / f"seed{seed}",seed,policy,horizon)
             for name,(seeds,policies,horizon) in GRIDS.items() for seed in seeds for policy in policies]
    if args.run:
        args.root.mkdir(parents=True)
        with concurrent.futures.ThreadPoolExecutor(args.workers) as pool:
            list(pool.map(run,tasks))
    rows = [r for _,folder,seed,policy,horizon in tasks for r in audit(folder,seed,policy,horizon)]
    writer = csv.DictWriter(sys.stdout, fieldnames=rows[0].keys(), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)


if __name__ == "__main__":
    main()
