"""Verify the longitudinal pilot from campaign bytes and the harness' reload records."""
import argparse
import csv
import gzip
import hashlib
import json
from pathlib import Path


def require(result, context):
    if not result:
        raise ValueError(context)


def track(root, seed, route):
    folder = Path(f"{root}-{seed}-{route}")
    log = Path(str(folder) + ".log").read_text()
    require(log.count("CAREER HORIZON PASS") == 1, str(folder))
    history, past, end, rows = [], [], "2026-07-01", []
    for year in (1, 5, 10, 25, 50):
        slot = folder / f"{route}-{year}.json"
        data = slot.read_bytes()
        digest = hashlib.sha256(data).hexdigest()
        key = f"{route} Y{int(end[:4])-2025}-{year} | "
        require(log.count(f"{key}reload=identical bytes={len(data)} sha256={digest}") == 1, str(slot))
        w = json.loads(gzip.decompress(data) if data.startswith(b"\x1f\x8b") else data)
        today = f"{2026+year}-07-01"
        require(w["CurrentDate"] == today and w["RandomSeed"] == seed, f"wrong control {slot}")
        c = w["PersonalCareer"]
        me = c["CharacterId"]["Value"]
        home = w["SelectedOrganizationId"]
        g, = (o for o in w["Organizations"] if o["Id"] == home)
        h = w["History"]
        work = c["Commitments"]
        require(h[:len(history)] == history and work[:len(past)] == past, f"rewritten past {slot}")
        source = {e["Id"]: e for e in h}
        require(len(source) == len(h) and all(source[a["RecordId"]["Value"]]["Date"] == a["On"]
                                              for a in work), f"history gap {slot}")
        dates = lambda n: [a["On"] for a in work if a["Kind"] == n]
        breaks, returns, promises = dates(8), dates(11), dates(12)
        require(len(returns) <= len(breaks) <= 1 and c["IsRetired"] == (len(breaks) > len(returns)),
                f"wrong active state {slot}")
        if route in ("comeback", "return-sponsor"):
            require(not promises or route == "return-sponsor" and returns and returns[0] < promises[0],
                    f"early referral {slot}")
        bids = {b["Id"]: b for b in w["MembershipCandidacies"]}
        sponsored = [bids[a["Subject"]] for a in work if a["Kind"] == 12]
        require(all(b["OrganizationId"] == home and b["Recommendation"]["CharacterId"] == me
                    and b["CharacterId"] == a["Counterpart"]["Value"] and b["NominatedOn"] == a["On"]
                    for b, a in zip(sponsored, (a for a in work if a["Kind"] == 12))), f"unlinked bid {slot}")
        games = [p["Outcome"] for p in w["MatchdayPlans"] if p["OrganizationId"] == home and p["Outcome"]
                 and end < p["Outcome"]["ResolvedOn"] <= today]
        stamps = [s for s in w["PassportStamps"] if s["CharacterId"] == me]
        holder, = (x for x in w["Characters"] if x["Id"] == me)
        age = int(today[:4])-int(holder["BirthDate"][:4])-(today[5:] < holder["BirthDate"][5:])
        require(f"{key}{today} age={age} " in log, f"age mismatch {slot}")
        members = [k for k, v in g["Members"].items() if v in (1, 2, 3, 4, 5)]
        require(not g["LeaderId"] or g["LeaderId"] in members, f"leader {slot}")
        after = h[len(history):]
        rows.append(dict(seed=seed, route=route, years=year, age=age, health=c["Health"], family=c["FamilySupport"],
                         break_day="".join(breaks), return_day="".join(returns), retired=c["IsRetired"],
                         lessons=len(dates(9)), learners=len({a["Counterpart"]["Value"] for a in work if a["Kind"] == 9}),
                         referrals=len(promises), first_referral=next(iter(promises), ""),
                         admitted=sum(b["Status"] == 1 for b in sponsored), stories=len(dates(14)),
                         passport=len(stamps), away=sum(s["Venue"] == 1 for s in stamps),
                         grounds=len({(s["Country"], s["City"], s["Ground"]) for s in stamps}),
                         members=len(members), leader=g["LeaderId"], group_cash=g["Cash"],
                         interval_group_games=len(games), interval_seats=sum(len(p["AttendeeIds"]) for p in games),
                         interval_records=len(after), interval_types=len({e["Type"] for e in after}),
                         history=len(h), slot_bytes=len(data), sha256=digest))
        history, past, end = h, work, today
    return rows


def compare(original, paired):
    rows = []
    for seed in (99, 2026):
        base = track(original, seed, "comeback")
        control = track(paired, seed, "comeback")
        require(base == control, f"original and repeated comeback differ for seed {seed}")
        branch = track(paired, seed, "return-sponsor")
        for a, b in zip(control, branch):
            for field in ("return_day", "break_day"):
                require(a[field] == b[field], f"unmatched break for seed {seed}")
            require((a["sha256"] == b["sha256"]) == (b["referrals"] == 0),
                    f"unexplained divergence for {seed} year {a['years']}")
        require(branch[-1]["referrals"] and branch[-1]["return_day"], f"untested fork for {seed}")
        rows.extend(control + branch + track(original, seed, "handover") + track(original, seed, "defer"))
    return rows


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("original", type=Path, help="directory prefix for comeback, handover and defer")
    cli.add_argument("paired", type=Path, help="directory prefix for comeback and return-sponsor")
    cli.add_argument("report", type=Path)
    args = cli.parse_args()
    records = compare(args.original, args.paired)
    with args.report.open("x", newline="") as output:
        writer = csv.DictWriter(output, fieldnames=records[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(records)
    print(f"{len(records)} pilot checkpoints and 10 exact repeated controls")
