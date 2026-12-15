"""Reconcile completed Phase 7.2 horizon jobs. Read-only over all supplied evidence.

Use one or more ROOT/seedN/policy directories by passing the ROOT arguments.
An extra root may have shorter personal horizons. Each policy/seed is a
single trajectory. Do not mix builds or pass repeated runs as new campaigns.
"""
import argparse
from collections import Counter, defaultdict
import csv
from decimal import Decimal
import gzip
import hashlib
import json
from pathlib import Path
import re
import statistics
import sys

from phase71_campaigns import YEARS
from phase71_results import balance, require, STAGES

PILOT = {"North Stand Collective": 1000, "Railway Terrace Group": 620}
ROLES = ("Candidate", "NewMember", "RegularMember", "ActiveMember", "Organizer", "Veteran",
         "InactiveMember", "FormerMember", "ExpelledMember")
FOLLOW = ("StandPairTrained", "StandPairCloser", "StandPairMissed", "ArchiveSkillPassed", "ArchiveLessonMissed")


def compact(counts):
    return json.dumps(dict(sorted(counts.items())), separators=(",", ":"), default=str)


def season(when):
    # July 1 is day one. A record exactly on the checkpoint belongs to the
    # following season and is excluded only from the completed-season counts.
    return int(when[:4]) - 2026 - int(when[5:10] < "07-01")


def finances(world, group, years):
    owner = group["Id"]
    row = balance(world, group, PILOT[group["Name"]])
    debts = [x for x in world["RelationshipFacts"] if x["Kind"] == 1
             and x["From"] == owner and not x.get("ResolvedOn")]
    owed = sum(x["Amount"] for x in debts)
    bills = sum(x["Amount"] for x in debts if x.get("To") and x.get("DueOn")
                and x["DueOn"] <= f"{2027 + years}-07-01")
    dues_roles = sum(2 <= role <= 4 for role in group["Members"].values())
    row.update(obligations=owed, defaulted=sum(x["Amount"] for x in debts if x.get("DefaultedOn")),
               due_next_year=bills, cash_less_pledges=group["Cash"] - owed, dues_roles=dues_roles)
    restricted = {m["TransactionId"] for fund in world["RestrictedFunds"] if fund["HolderId"] == owner
                  for m in fund["Movements"]}
    actor = world.get("PersonalCareer", {}).get("CharacterId", {}).get("Value")
    by_account = defaultdict(Counter)
    paid_last_year = 0
    for txn in world["Transactions"]:
        parties = (txn["Source"], txn["Destination"])
        if txn["Id"] in restricted:
            account = "restricted"
        elif owner in parties:
            account = "ordinary"
        elif actor and actor in parties:
            account = "personal"
        else:
            continue
        bucket = account + ("_credits" if txn["Amount"] >= 0 else "_debits")
        by_account[bucket][txn["Category"]] += abs(txn["Amount"])
        if bucket == "ordinary_debits" and season(txn["Date"]) == years-1:
            paid_last_year += abs(txn["Amount"])
    row.update({name: compact(totals) for name, totals in by_account.items()})
    row.update(paid_last_year=paid_last_year,
               cash_months=round(12*group["Cash"]/paid_last_year, 2) if paid_last_year else "")
    if actor:
        member = by_account["personal_debits"]["Personal: Member contribution"]
        row.update(member_payments=member, disposable=row["personal_income"]-row["essentials"]-row["home_help"]-member)
    return row


def indicators(world, years):
    owner = world["SelectedOrganizationId"]
    group = next(o for o in world["Organizations"] if o["Id"] == owner)
    row = dict(organization=group["Name"], **finances(world, group, years))
    other, = (o for o in world["Organizations"] if o["Id"] != owner)
    other_ledger = balance(world, other, PILOT[other["Name"]])
    row.update(other_cash=other_ledger["cash"], other_roster=sum(1 <= r <= 5 for r in other["Members"].values()))
    history = [h for h in world["History"] if owner in h["RelatedEntityIds"]]
    records = Counter(h["Type"] for h in history)
    stage = next((STAGES[h["Type"]] for h in reversed(history)
                  if h["Type"] in STAGES and h["RelatedEntityIds"][0] == owner), "Operating")
    roster = {m for m, role in group["Members"].items() if 1 <= role <= 5}
    roles = Counter(group["Members"].values())
    require(all(r in range(len(ROLES)) for r in roles), "unknown role")
    registered = len(roster) + roles[0] + roles[6]
    ages = [2026+years-int(c["BirthDate"][:4])-int(c["BirthDate"][5:] > "07-01")
            for c in world["Characters"] if c["Id"] in roster]
    require(len(ages) == len(roster), "missing birth date")
    admissions = Counter(b["AdmittedBy"] for b in world["MembershipCandidacies"]
                         if b["OrganizationId"] == owner and b.get("AdmittedBy") is not None)
    require(sum(admissions.values()) == records["CandidateAdmitted"], "admission history mismatch")
    changes = Counter()
    pause_dates = []
    for h in history:
        if h["Type"] == "MembershipDuesPaused":
            pause_dates.append(int(h["Date"][:4])*12 + int(h["Date"][5:7]))
        if h["Type"] == "MembershipChanged":
            m = re.search(r" moved from (\w+) to (\w+) in ", h["Description"])
            require(m and m[1] in ROLES and m[2] in ROLES, "unrecognized membership change")
            changes[m[1] + ">" + m[2]] += 1
    exits = sum(n for k, n in changes.items() if k.endswith((">FormerMember", ">ExpelledMember")))
    intervals = [b-a for a, b in zip(pause_dates, pause_dates[1:])]
    row.update(stage=stage, dissolved=records["OrganizationDissolved"], revived=records["OrganizationRevived"],
               registered=registered, active=len(roster), active_ratio=round(len(roster)/registered, 4) if registered else "",
               roles=compact({ROLES[k]: v for k, v in roles.items()}), core=roles[3]+roles[4], inactive=roles[6],
               under26=sum(a < 26 for a in ages), age26_64=sum(26 <= a < 65 for a in ages),
               age65plus=sum(a >= 65 for a in ages), median_age=statistics.median(ages) if ages else "",
               admissions=records["CandidateAdmitted"], recommendation=admissions[0], trial=admissions[1],
               waiver=admissions[2], exits=exits, transitions=compact(changes),
               volunteers=records["RotaVolunteer"], missed_season_disputes=records["RotaGrievance"],
               repaired=records["RotaRepaired"], breaks=records["RotaLeave"], returns=records["RotaReturn"],
               unsupported_exits=records["RotaResigned"], veteran_handoffs=records["RotaElder"],
               retirements=records["RotaRetired"], seat_exits=records["NpcAwayMemberLeft"],
               eviction_splits=records["AssociationCommitteeSplit"], failed_handoffs=records["AssociationFailedHandover"],
               office_open=int(not group.get("LeaderId")), vacancies=records["LeadershipVacated"],
               successions=records["LeadershipSuccession"], confidence=group["LeadershipConfidence"],
               appointed=records["RotaAppointed"], withdrawn=records["RotaWithdrawn"],
               delivered=records["RotaDelivered"], delayed=records["RotaWaiting"], failed=records["RotaUnfilled"],
               refused=records["RotaDeclined"], uncovered=records["RotaUncovered"],
               unused_paid=sum(len(h["RelatedEntityIds"])-2 for h in history if h["Type"] == "RotaUncovered"),
               dues_pauses=len(pause_dates), dues_resumed=records["MembershipDuesResumed"],
               pause_spacing_months=statistics.median(intervals) if intervals else "",
               rent=records["HeadquartersRentPaid"])
    plans = [p for p in world["MatchdayPlans"] if p["OrganizationId"] == owner and p.get("Outcome")]
    # The balanced harness declines an away booking after a loss. Check the
    # result sequence and actual receipts independently of that decision code.
    booked = {p["FixtureId"] for p in plans}
    fixtures = sorted((f for f in world["Fixtures"] if f.get("Result")
                       and group["ClubId"] in (f["HomeClubId"], f["AwayClubId"])), key=lambda f: f["Date"])
    lost = False
    losses = away_after_loss = booked_after_loss = 0
    for fixture in fixtures:
        away = fixture["AwayClubId"] == group["ClubId"]
        if lost and away:
            away_after_loss += 1
            booked_after_loss += fixture["Id"] in booked
        result = fixture["Result"]
        margin = result["HomeGoals"] - result["AwayGoals"]
        lost = margin > 0 if away else margin < 0
        losses += lost
    row.update(club_losses=losses, away_after_loss=away_after_loss, played_after_loss=booked_after_loss)
    outcomes = [p["Outcome"] for p in plans]
    attendees = [a for p in outcomes for a in p["AttendeeIds"]]
    require(len(attendees) == sum(s["OrganizationId"] == owner for s in world["PassportStamps"]),
            "attendance and passport counts differ")
    tail = set(range(max(0, years-5), years))
    recent_ids = {i for p in outcomes if season(p["ResolvedOn"]) in tail for i in p["AttendeeIds"]}
    issues = [i for i in world.get("FanzineIssues", []) if i["OrganizationId"]["Value"] == owner]
    require(len(issues) == records["FanzinePublished"], "publication history mismatch")
    projects = [e["Outcome"] for e in world["CommunityEvents"] if e["OrganizationId"] == owner
                and e.get("Outcome") and e["Outcome"]["Result"] == 1]
    shows = [c["Outcome"] for c in world["Choreographies"] if c["OrganizationId"] == owner and c.get("Outcome")]
    row.update(matches=len(plans), away=sum(p["Venue"] == 1 for p in plans), attendance=len(attendees),
               excluded=sum(len(p["LeftBehindIds"]) for p in outcomes), unique_attendees=len(set(attendees)),
               attending_roster_recent=len(roster & recent_ids), community=len(projects),
               community_participation=sum(len(p["Participants"]) for p in projects),
               publications=len(issues), copies=sum(i["Copies"] for i in issues), printed=records["ServicePrinted"],
               full=sum(c["Result"] == 2 for c in shows), partial=sum(c["Result"] == 1 for c in shows),
               failed_displays=sum(c["Result"] == 0 for c in shows), traditions=records["CommunityTraditionEstablished"],
               collectibles=sum(c["OwnerId"] == owner for c in world["Collectibles"]),
               banners=records["BannerCreated"], exhibitions=records["MuseumExhibitionOpened"])
    events = [e for e in world["TriggeredEvents"] if e["OrganizationId"] == owner]
    kinds = Counter(e["DefinitionId"] for e in events)
    active = {season(p["ResolvedOn"]) for p in outcomes if p["AttendeeIds"]}
    active |= {season(i["PublishedOn"]) for i in issues} | {season(p["Date"]) for p in projects}
    visible = {c["HistoryId"] for c in shows if c["Result"] > 0}
    active |= {season(h["Date"]) for h in history if h["Id"] in visible or h["Type"] == "MuseumExhibitionOpened"}
    active &= set(range(years))
    triggered = {season(e["TriggeredOn"]) for e in events}
    require(row["unused_paid"] <= row["excluded"], "staffing losses exceed exclusions")
    row.update(events=len(events), event_kinds=len(kinds), events_by_type=compact(kinds),
               answered=sum(bool(e.get("SelectedChoiceId")) for e in events),
               distinct_answers=len({(e["DefinitionId"], e["SelectedChoiceId"]) for e in events if e.get("SelectedChoiceId")}),
               followups=sum(records[t] for t in FOLLOW), followup_types=compact({t: records[t] for t in FOLLOW if records[t]}),
               active_seasons=len(active), quiet_active=len(active-triggered), recent_active=len(active & tail),
               recent_events=sum(season(e["TriggeredOn"]) in tail for e in events),
               recent_quiet_active=len((active-triggered) & tail), history=len(history), world_history=len(world["History"]))
    if career := world.get("PersonalCareer"):
        actor = career["CharacterId"]["Value"]
        role = group["Members"].get(actor)
        row.update(personal_start=("regular", "trainee", "carer")[career.get("Opening", 0)],
                   employment=("Unemployed", "PartTime", "FullTime")[career["Employment"]],
                   health=career["Health"], family=career["FamilySupport"], reputation=career["Reputation"],
                   role=ROLES[role] if role is not None else "Outside", personal_leader=int(group.get("LeaderId") == actor),
                   personal_visits=sum(s["CharacterId"] == actor for s in world["PassportStamps"]),
                   duties=len(career.get("Duties", [])), study=career["EducationSessions"])
    return row


def trajectory(folder, revision):
    policy = folder.name
    seed = int(folder.parent.name[4:])
    log = folder.with_suffix(".log").read_text()
    seconds = Decimal(folder.with_suffix(".seconds").read_text().strip())
    personal = "CAREER HORIZON PASS" in log
    require(seconds > 0 and personal != ("GROUP HORIZON PASS" in log), f"missing horizon receipt {folder}")
    horizon = int(re.search(r"pilot \| (\d+) years", log)[1]) if personal else 50
    expected = [n for n in YEARS if n <= horizon]
    require(horizon in YEARS and sorted(int(f.stem.split("-")[-1]) for f in folder.glob(policy+"-*.json")) == expected,
            f"incomplete checkpoints {folder}")
    short_weeks = unmet = previous = 0
    for year in expected:
        path = folder / f"{policy}-{year}.json"
        raw = path.read_bytes()
        digest = hashlib.sha256(raw).hexdigest()
        if year == horizon:
            require(raw == (folder / "reload.json").read_bytes(), f"final reload mismatch {path}")
        data = json.loads(gzip.decompress(raw), parse_float=Decimal)
        date = f"{2026+year}-07-01"
        require(data["RandomSeed"] == seed and data["CurrentDate"] == date
                and bool(data.get("PersonalCareer")) == personal, f"wrong campaign at {path}")
        metrics = indicators(data, year)
        del data
        checkpoint = ""
        if personal:
            segment = "\n".join(line for line in log.splitlines() if line.startswith(f"{policy} Y{previous+1}-{year} | "))
            require(f"reload=identical bytes={len(raw)} sha256={digest}" in segment, f"save mismatch {path}")
            savings = re.search(r"savings=([\d.]+)", segment)
            require(savings and Decimal(savings[1]) == metrics["personal_cash"], f"personal ledger mismatch {path}")
            distress = re.search(r"shortWeeks=(\d+) unmet=([\d.]+)", segment)
            require(distress, f"missing household costs {path}")
            short_weeks += int(distress[1])
            unmet += Decimal(distress[2])
            metrics.update(short_weeks=short_weeks, unmet=unmet)
        else:
            record = re.search(fr"^{re.escape(policy)} {year} {date} cash=([\d.]+) members=(\d+) stage=(\w+) elapsed=(\d+) sha256=(\w+)$",
                               log, re.MULTILINE)
            require(record and record[5].lower() == digest and Decimal(record[1]) == metrics["cash"]
                    and int(record[2]) == metrics["registered"] and record[3] == metrics["stage"], f"log mismatch {path}")
            checkpoint = int(record[4])
        yield dict(revision=revision, mode="personal" if personal else "group", policy=policy,
                   seed=seed, horizon=horizon, year=year, **metrics, save_bytes=len(raw), checkpoint_ms=checkpoint,
                   total_seconds=seconds if year == horizon else "", sha256=digest, evidence=str(path))
        previous = year


def read_grid(roots, revision, starts_revision):
    rows = []
    seen = set()
    for root in roots:
        folders = sorted(d for d in root.glob("seed*/*") if d.is_dir() and re.fullmatch("seed-?[0-9]+", d.parent.name))
        require(folders, f"no campaign directories under {root}")
        for folder in folders:
            samples = list(trajectory(folder, starts_revision if root.name == "starts" else revision))
            key = tuple(samples[-1][k] for k in ("mode", "policy", "seed"))
            require(key not in seen, f"repeated trajectory {key}")
            seen.add(key)
            rows.extend(samples)
            print(folder, "verified", file=sys.stderr, flush=True)
    return rows


def span(values):
    lo, hi = min(values), max(values)
    if lo == hi:
        return str(lo)
    if isinstance(lo, str):
        return ", ".join(sorted(set(values)))
    return f"{lo} to {hi}" if lo < 0 else f"{lo}–{hi}"


def by_policy(samples):
    buckets = defaultdict(list)
    for r in samples:
        buckets[r["policy"]].append(r)
    return dict(sorted(buckets.items()))


def distribution(sample, key):
    values = [r[key] for r in sample]
    return f"{min(values)} / {statistics.median(values)} / {max(values)}"


def table(headers, rows):
    lines = ["| " + " | ".join(headers) + " |", "|---" + "|---:" * (len(headers)-1) + "|"]
    lines.extend("| " + " | ".join(map(str, row)) + " |" for row in rows)
    return "\n".join(lines)


def ranges(samples, columns):
    return table(["Policy", "Runs", *columns.values()],
                 ([name, len(runs), *(span([r[k] for r in runs]) for k in columns)]
                  for name, runs in by_policy(samples).items()))


def paired(a, b, names):
    pairs = [(r, t) for r in a for t in b if r["seed"] == t["seed"]]
    require(pairs, "no common seeds")
    diffs = []
    for key, label in names.items():
        changes = [t[key]-r[key] for r, t in pairs]
        diffs.append(f"{label} {span(changes)}")
    return f"({len(pairs)} paired seeds) " + ", ".join(diffs) + "."


def report(rows, roots, revision, starts_revision):
    endpoints = [r for r in rows if r["year"] == r["horizon"]]
    long = [r for r in endpoints if r["year"] == 50]
    groups = [r for r in long if r["mode"] == "group"]
    personal = [r for r in long if r["mode"] == "personal"]
    shorter = [r for r in endpoints if r["year"] < 50]
    blocks = [
        "# Phase 7.2 campaign balance",
        f"**{len(endpoints)} distinct trajectories, {len(rows)} checked saves.** "
        f"{len(groups)} management and {len(personal)} personal campaigns reached 50 years. "
        f"{len(shorter)} shorter runs are shown separately. A year is a checkpoint in one campaign. "
        "Policies sharing a seed are paired observations. This design cannot estimate population probabilities.",
        "On 1 July 2026 both groups support Red Stars in Moscow. North Stand Collective starts management with "
        "1,000 cash, an active leader and a regular member. Personal careers start in Railway Terrace Group with "
        "620 group cash, an organizer as leader and Elena as an active member. These runs hold the two-group pilot "
        "world fixed. The [CSV](PHASE_72_BALANCE.csv) gives every seed, opening, input path, save digest and checkpoint.",
        "## Coverage and spread",
    ]
    coverage = defaultdict(list)
    for r in endpoints:
        coverage[r["mode"], r["horizon"], r["revision"]].append(r)
    blocks.append(table(["Mode", "Years", "Build", "Runs", "Seeds", "Save MiB", "Wall seconds"],
        ([mode, horizon, rev, len(sample), ", ".join(map(str, sorted({r["seed"] for r in sample}))),
          span([round(r["save_bytes"]/1048576, 2) for r in sample]), span([r["total_seconds"] for r in sample])]
         for (mode, horizon, rev), sample in sorted(coverage.items()))))
    blocks.append("Save sizes and full process durations give endpoint ranges. Parallel scheduling affects elapsed time. "
                  "Tables below show observed minima and maxima, collapsing identical values. Policy grids can differ in size.")
    if groups:
        blocks += ["## Management after 50 years",
                   ranges(groups, {"active":"Active", "registered":"Reg.", "admissions":"In", "exits":"Out",
                                   "successions":"Successions", "delivered":"Lists delivered", "unused_paid":"Unfilled seats",
                                   "attendance":"Visits", "excluded":"Excluded", "cash":"Cash"}),
                   ranges(groups, {"receipts":"Income", "spending":"Spend", "operations_spent":"Operations",
                                   "restricted_left":"Restricted", "publications":"Issues", "full":"Full displays",
                                   "community":"Projects", "events":"Triggers", "event_kinds":"Kinds",
                                   "followups":"Follow-ups", "recent_events":"Last 5 y"})]
        policies = by_policy(groups)
        observations = []
        for source, target, metrics in [
            ("expansion", "decentralized", {"active":"roster", "exits":"exits", "unused_paid":"unfilled paid places",
                                           "attendance":"visits", "cash":"cash"}),
            ("controlled", "balanced", {"attendance":"visits", "publications":"issues", "community":"projects",
                                        "cash":"cash"}),
            ("neglect", "rebuild", {"revived":"revivals", "active":"roster", "community":"projects", "cash":"cash"}),
            ("pivot", "studio", {"active":"roster", "exits":"exits", "publications":"issues", "full":"full displays"})]:
            a, b = policies.get(source, []), policies.get(target, [])
            if {r["seed"] for r in a} & {r["seed"] for r in b}:
                observations.append(f"- **{target} minus {source}** " + paired(a, b, metrics))
        if observations:
            blocks += ["### Same-seed differences", "\n".join(observations),
                       "Decentralized appoints a travel coordinator during recruitment. Balanced combines cautious recruitment "
                       "with conditional trips, printing and community work. Rebuild resumes after five years of neglect. "
                       "Pivot moves from travel into production after ten years, while studio switches from production to growth. "
                       "These multi-year differences combine many subsequent decisions. Use controlled forks for attribution."]
        varying = [p for p, sample in policies.items() if len({(r["cash"], r["active"], r["exits"], r["attendance"],
                   r["excluded"], r["successions"], r["events"]) for r in sample}) > 1]
        multi = sum(len(sample) > 1 for sample in policies.values())
        blocks.append(f"{len(varying)} of {multi} management policies tested on multiple seeds varied in cash, active roster, "
                      f"exits, attendance, exclusions, succession or event totals. Policies with observed variation include "
                      f"{', '.join(varying) or 'none'}. Repeated results can follow from the same recruitment order, "
                      "fixed prices and booking rules. Result-sensitive booking and event eligibility can distinguish seeds.")
        if "balanced" in policies:
            b = policies["balanced"]
            total = sum(r["away_after_loss"] for r in b)
            trips = sum(r["played_after_loss"] for r in b)
            blocks.append(f"Balanced groups faced {span([r['away_after_loss'] for r in b])} away fixtures immediately "
                          f"following a loss. They took {trips} of {total} such trips, consistent with the harness's "
                          "result-sensitive booking rule." if trips == 0 else
                          f"Balanced groups took {trips} of {total} away trips immediately following a loss. "
                          "Check the actual booking dates against the date when the preceding result was known.")
            high = max(b, key=lambda r: r["restricted_left"])
            blocks.append(f"The largest balanced community fund closed at {high['restricted_left']} on seed {high['seed']}. "
                          f"It received {high['restricted_in']} and spent {high['restricted_out']}. Ordinary reserves "
                          f"were {high['cash']}. Donations scale with voting membership. The policy schedules four "
                          "local events per year. Watch for idle earmarked money in large groups.")
        conservative = policies.get("conservative", [])
        if conservative and all(r["pause_spacing_months"] != "" for r in conservative):
            blocks.append("The conservative policy repeatedly crossed its reserve thresholds. "
                          f"Each run paused collection {span([r['dues_pauses'] for r in conservative])} times and "
                          f"resumed {span([r['dues_resumed'] for r in conservative])} times. Median spacing between pauses "
                          f"was {span([r['pause_spacing_months'] for r in conservative])} months. "
                          "Predictable cycling remains visible under the same one-home-booking rule.")
        if "creative" in policies and "heritage" in policies:
            blocks.append("Small groups retained specialist outcomes. Creative completed "
                          f"{span([r['full'] for r in policies['creative']])} displays. Heritage opened "
                          f"{span([r['exhibitions'] for r in policies['heritage']])} exhibitions. "
                          "These outputs and the dated issues measure cultural production. Attendance or closing cash alone "
                          "would miss that distinction.")
        small = [r for r in groups if not r["admissions"] and r["active"] == 2 and r["stage"] == "Operating"]
        if small:
            blocks.append(f"**Founder turnover remains limited.** {len(small)} runs ended with two active members and "
                          f"no admissions ({', '.join(by_policy(small))}). The volunteer review requires a prior admission "
                          "and at least four stored membership entries. Check the two-person group separately before "
                          "extrapolating the recruited group's generational turnover.")
    if personal:
        blocks += ["## Personal careers after 50 years",
                   ranges(personal, {"personal_start":"Start", "disposable":"Disposable", "personal_cash":"Savings",
                                     "short_weeks":"Short weeks", "unmet":"Unmet", "family":"Family", "health":"Health",
                                     "personal_visits":"Visits", "role":"Role", "reputation":"Reputation"}),
                   f"Reputation minimum / median / maximum across the {len(personal)} endpoints was "
                   f"{distribution(personal, 'reputation')}. {sum(r['personal_leader'] for r in personal)} held the chair. "
                   "Disposable income excludes starting savings and subtracts paid essentials, home help and member contributions. "
                   "Unmet bills are separate. See the [career report](PHASE_72_CAREER_REPORT.md) for role and household details."]
    for year in sorted({r["year"] for r in shorter if r["mode"] == "personal"}):
        blocks += [f"### Separate year {year} endpoints",
                   ranges([r for r in shorter if r["year"] == year and r["mode"] == "personal"],
                          {"personal_cash":"Savings", "family":"Family", "short_weeks":"Short weeks",
                           "personal_visits":"Visits", "reputation":"Reputation"})]
    if long:
        blocks += ["## Trajectories and late activity",
                   "Cells follow years 1 → 5 → 10 → 25 → 50 on seed 99 where present, otherwise the lowest available seed. "
                   "Management shows current roster, cumulative exclusions and cash. Careers show savings, reputation and family support."]
        examples = []
        for name in ("expansion", "decentralized", "balanced", "rebuild", "press", "recovery", "council"):
            options = [r for r in long if r["policy"] == name]
            if not options:
                continue
            r = min(options, key=lambda a: (a["seed"] != 99, a["seed"]))
            samples = [v for v in rows if v["policy"] == name and v["seed"] == r["seed"] and v["mode"] == r["mode"]]
            keys = ("active", "excluded", "cash") if r["mode"] == "group" else ("personal_cash", "reputation", "family")
            examples.append([name, r["seed"], *(" / ".join(str(v[k]) for k in keys) for v in samples)])
        if examples:
            blocks.append(table(["Policy", "Seed", *map(str, YEARS)], examples))
        blocks.append(table(["Mode", "Runs", "Active seasons", "Quiet active", "Active in last 5", "Active but no trigger in last 5",
                             "Dissolutions", "Revivals"],
            ([mode, len(sample), sum(r["active_seasons"] for r in sample), sum(r["quiet_active"] for r in sample),
              sum(r["recent_active"] > 0 for r in sample),
              sum(r["recent_active"] > 0 and not r["recent_events"] for r in sample),
              sum(r["dissolved"] for r in sample), sum(r["revived"] for r in sample)]
             for mode, sample in (("Management", groups), ("Career group", personal)) if sample)))
        blocks.append("A July–June season counts as active with a group attendee, issue, exhibition opening, completed community project or "
                      "partial/full display. Quiet means zero selected-group event triggers in that season. The last-five "
                      "columns count campaigns. Individual work, off-screen NPC triggers and routine payments do not count as "
                      "selected-group decisions. An invitation or an answered prompt alone cannot establish engagement.")
    blocks += ["## Definitions and verification",
               "- Active follows the matchday roster before individual restrictions. Registration also includes candidates and inactive "
               "members. Admissions use recorded routes. Exits count transitions to former or expelled. The CSV separates "
               "exclusion grievances, breaks, unsupported resignations, returns, retirement, seat exits and room loss.\n"
               "- Visits and exclusions count person-fixtures. Unfilled seats are the paid subset missed for staffing. "
               "A delivered list can still have insufficient capacity. Delayed, failed and refused tasks have separate columns.\n"
               "- Credit and debit maps preserve all categories by account. Restricted funds stay outside cash. Outstanding "
               "obligations include undated pledges. Cash months divides ordinary cash by average monthly debits in the last "
               "completed year and stays blank without spending. It is a historical ratio.\n"
               "- Follow-ups count recorded partnership, training, missed practice and archive teaching outcomes. "
               "The event and consequence maps allow comparison without counting every archival entry as an event.\n"
               "- The verifier checks both organization ledgers, restricted movements, duplicate transaction IDs, admissions, "
               "passport totals, publications and checkpoint receipts. Each endpoint reload must be byte-identical. "
               "Group checkpoint milliseconds are cumulative. Process wall seconds appear once per run.",
               "## Reproduce",
               "```sh\npython3.11 -B tools/qa/phase72_results.py " + " ".join(map(str, roots))
               + f" --revision '{revision}' --starts-revision '{starts_revision}'\n```"]
    return "\n\n".join(blocks) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("roots", type=Path, nargs="+")
    parser.add_argument("--revision", required=True, help="Build identifier of the supplied campaign series")
    parser.add_argument("--starts-revision", help="Build of any additional short campaign root named starts")
    parser.add_argument("--out", type=Path, default=Path("docs/production"))
    args = parser.parse_args()
    short_build = args.starts_revision or args.revision
    rows = read_grid(args.roots, args.revision, short_build)
    document = report(rows, args.roots, args.revision, short_build)
    args.out.mkdir(parents=True, exist_ok=True)
    with (args.out/"PHASE_72_BALANCE.csv").open("w", newline="", encoding="utf-8") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(dict.fromkeys(k for row in rows for k in row)), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    (args.out/"PHASE_72_BALANCE.md").write_text(document, encoding="utf-8")
    print(f"Verified {len(rows)} checkpoints and wrote {args.out}/PHASE_72_BALANCE.{{csv,md}}")


if __name__ == "__main__":
    main()
