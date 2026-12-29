"""Audit standalone starts, first away travel, founder roles and restored personal campaigns."""
import argparse
import csv
import gzip
from datetime import date
from hashlib import sha256
from pathlib import Path
from uuid import UUID

from phase9_regional_budget import read, require, verify

ROOT = Path(__file__).resolve().parents[2]


def index(name):
    with (ROOT / "docs/qa" / f"PHASE_9_{name}.csv").open() as f:
        rows = list(csv.DictReader(f))
    keyed = {r["circuit"]: r for r in rows}
    require(len(keyed) == len(rows) > 0, "missing or repeated circuit")
    return keyed


def checked(path, digest):
    data = path.read_bytes()
    require(sha256(data).hexdigest().upper() == digest, f"source changed: {path.name}")
    return read(data)


def source(census):
    code = census["key"].removeprefix("terrace-")
    register = checked(ROOT / f"src/Terrace.Core/Content/{code}-v1.json", census["digest"])
    require(register["key"] == census["key"] and register["epoch"] == census["epoch"]
            and register["revision"] == census["revision"] and register["source"].strip(), "wrong register")
    packs = {}
    for p in register["packs"]:
        require(set(p["requires"]) <= packs.keys() and p["key"] not in packs, "unresolved pack")
        packs[p["key"]] = checked(ROOT / f"src/Terrace.Application/Content/{p['key']}.json", p["digest"])
    region, = register["regions"]
    league = packs[region["pack"]]
    require(league["source"].strip() and league["id"] == region["pack"], "no source")
    return region, league, packs[region["pack"] + "-groups"]


def local_count(row):
    require(row["local"] or not any(row[k] for k in ("oral", "history", "retrospective")),
            "another group's record counted as local")
    require(row["history"] >= 0 and (not row["retrospective"] or row["history"] > 0), "invalid reference")
    return int(row["local"] and row["history"] > 0)


def coverage(census, portraits, venues):
    region, league, groups = source(census)
    rows = census["rows"]
    clubs = {club["id"]: club for club in league["clubs"]}
    grounds = {g["id"]: g for g in league["venues"]}
    declared = {m["club"] for m in region["memberships"] if m["association"] == region["association"]
                and m["since"] <= census["epoch"] and (not m.get("until") or m["until"] >= census["epoch"])}
    require({r["club"] for r in rows} == clubs.keys() == declared, "club mismatch")
    roster = {str(UUID(f"20000000-0000-0005-0000-{x['slot']:012x}")): x for x in groups}
    require({r["group"] for r in rows} == roster.keys() and len(roster) == len(groups) == len(rows)
            == int(portraits["groups"]) == int(venues["groups"]), "missing group")
    require(sum(r["members"] for r in rows) == int(portraits["founders"]) ==
            int(portraits["verified_plates"]) + int(portraits["initials"]), "founder count")
    for r in rows:
        club = clubs[r["club"]]
        group = roster[r["group"]]
        ground = grounds[r["ground"]]
        require(r["city"] in region["cities"] and ground["cityId"] == r["city"] and
                club["venueId"] == r["ground"] and r["source"].lower() == ground["provenance"]
                and group["clubId"] == r["club"] and r["members"] == len(group["members"])
                and r["country"] == region["country"] and r["region"] == region["id"]
                and r["union"] == region["association"], "geography, registration or membership")
        require(r["regular"] and r["leader"] not in r["regular"] and r["games"] > 0 and
                census["epoch"] <= r["first"] <= r["departure"] and
                census["epoch"] <= r["close"] < r["departure"] and min(r["minutes"], r["km"]) > 0,
                "actor or travel mismatch")
    distinct = lambda k: len({r[k] for r in rows})
    return dict(circuit=census["key"], geography=rows[0]["name"], geography_ru=rows[0]["ru"],
                association=rows[0]["association"], divisions=" / ".join(sorted({r["division"] for r in rows})),
                clubs=len(clubs), groups=len(rows), cities=distinct("city"), home_grounds=distinct("ground"),
                cities_with_aliases=len({r["city"] for r in rows if r["aliases"]}),
                first=min(r["first"] for r in rows), last_opener=max(r["first"] for r in rows),
                min_games=min(r["games"] for r in rows), max_games=max(r["games"] for r in rows),
                min_km=min(r["km"] for r in rows), max_km=max(r["km"] for r in rows),
                group_holds=sum(r["hold"] for r in rows), local_records=sum(map(local_count, rows)),
                retrospective=sum(r["retrospective"] for r in rows), oral_tables=sum(r["oral"] for r in rows),
                language_options=" / ".join(sorted({x for r in rows for x in r["languages"]})),
                founders=portraits["founders"], portraits=portraits["verified_plates"], initials=portraits["initials"],
                native_away_pair=venues["native_pair_fixture"], source_pack=region["pack"], rights="pending review")


def settlement(state, opening, role, day):
    group = opening["group"]
    meetings = [e for e in state["CommunityEvents"] if e["OrganizationId"] == group
                and e["ScheduledOn"] == day and e["Kind"] == 0]
    if not role["evening"]:
        require(not meetings and not role["receipt"] and not role["result"], "unreported opening meeting")
        return "not booked"
    require(role["chair"] and len(meetings) == 1, "wrong actor or duplicate meeting")
    meeting, = meetings
    outcome = meeting["Outcome"]
    require(meeting["Id"] == role["evening"] and meeting["TransactionId"] == role["receipt"]
            and meeting["Cost"] == role["cost"] and outcome and outcome["Date"] == meeting["EventDate"]
            and outcome["Result"] in (0, 1) and ("Understaffed", "Completed")[outcome["Result"]] == role["result"]
            and len(set(outcome["Participants"])) == role["participants"] == len(outcome["Participants"]),
            "wrong event outcome")
    payments = [t for t in state["Transactions"] if t["Id"] == role["receipt"]]
    require(len(payments) == 1 and payments[0]["Source"] == group and payments[0]["Date"] == day
            and payments[0]["Amount"] == -role["cost"] < 0 and payments[0]["Category"] == "Community event",
            "wrong meeting payment")
    history = {h["Id"]: h["Date"] for h in state["History"]}
    require(history.get(meeting["SchedulingHistoryId"]) == day and
            history.get(outcome["HistoryId"]) == meeting["EventDate"], "missing meeting history")
    return role["result"]


def role_at(root, entry, year, actor):
    opening = entry["rows"][0]
    summary = verify(root, year)
    data = read(gzip.decompress((root / f"year-{year}.json").read_bytes()))
    role = read((root / f"role-{year}.json").read_bytes())
    origin = data["CircuitOrigin"]
    epoch = date.fromisoformat(entry["epoch"])
    require((origin["Key"], origin["Seed"], origin["Revision"], origin["Digest"], origin["Epoch"]) ==
            (entry["key"], entry["seed"], entry["revision"], entry["digest"], entry["epoch"]) and
            (origin["Group"], origin["Club"], origin["City"]) ==
            (opening["group"], opening["club"], opening["city"]), "wrong start")
    require((summary["slot"], summary["route"], summary["seed"], summary["country"]) ==
            (entry["slot"], "road", entry["seed"], entry["key"]) and
            summary["date"] == epoch.replace(year=epoch.year+year).isoformat(), "wrong horizon")
    team, = [g for g in data["Organizations"] if g["Id"] == origin["Group"]]
    require(role["chair"] == (actor == "chair") and role["openingChair"] == opening["leader"]
            and role["now"] == team["LeaderId"] and
            (summary["person"] == opening["leader"] if role["chair"] else summary["person"] in opening["regular"]),
            "wrong founding role")
    result = settlement(data, opening, role, entry["epoch"])
    return dict(circuit=entry["key"], slot=entry["slot"], actor=actor, years=year, seed=entry["seed"],
                person=summary["person"], original_chair_still_in_office=role["now"] == opening["leader"],
                meeting=result, meeting_cost=role["cost"], participants=role["participants"],
                **{k: summary[k] for k in ("home", "away", "admitted", "shared", "stays", "periods", "visits",
                                          "unavailable", "unaffordable", "underpaid", "cashEnd", "health",
                                          "support", "history", "digest")})


def inspect(root, years, seed):
    portraits = index("COUNTRY_PRINTS")
    venues = index("STADIUM_STUDIES")
    require(venues.keys() == portraits.keys() == {p.name for p in root.iterdir() if p.is_dir()}, "missing pack")
    results, starts, seen = [], [], set()
    for key in sorted(venues):
        path = root / key
        entry = read((path / "starts.json").read_bytes())
        require(entry["key"] == key and entry["years"] == years and entry["seed"] == seed, "wrong run")
        require(not seen.intersection(r["group"] for r in entry["rows"]), "duplicated campaign group")
        seen.update(r["group"] for r in entry["rows"])
        starts.append(coverage(entry, portraits[key], venues[key]))
        for role in ("member", "chair"):
            previous = None
            for y in (n for n in (1, 5, 10) if n <= years):
                row = role_at(path / role, entry, y, role)
                if previous:
                    require(all(row[k] == previous[k] for k in ("person", "meeting", "meeting_cost", "participants"))
                            and all(row[k] >= previous[k] for k in ("home", "away", "history", "periods")),
                            "discontinuous career")
                previous = row
                results.append(row)
    return starts, results


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("directory", type=Path)
    cli.add_argument("out", type=Path)
    cli.add_argument("--years", type=int, choices=[1, 5, 10], default=5)
    cli.add_argument("--seed", type=int, default=99)
    args = cli.parse_args()
    starts, results = inspect(args.directory, args.years, args.seed)
    args.out.mkdir()
    for label, rows in (("READINESS", starts), ("REGIONAL_ROLES", results)):
        with (args.out / f"PHASE_9_{label}.csv").open("x") as f:
            writer = csv.DictWriter(f, fieldnames=rows[0], lineterminator="\n")
            writer.writeheader()
            writer.writerows(rows)
        print(label, len(rows))
