"""Audit 50-year social histories listed in a verified Phase 7.2 balance CSV."""
import argparse
from collections import Counter, defaultdict
import csv
from datetime import date
import gzip
import hashlib
import json
from pathlib import Path
import sys

from phase71_campaigns import GROUP, PERSONAL, SEEDS
from phase71_events import audit, RETURNS
from phase72_results import require, season, span, table

SERVICE = "group-service-v1"
ARCHIVE = "archive-custody-v1"
DUE = date.fromisoformat


def archive(world, logs, stats):
    """Match the original audience and artifact to its delayed paid or oral lesson."""
    people = {c["Id"]: c for c in world["Characters"]}
    gatherings = {g["Id"]: g for g in world["CommunityEvents"] if g.get("Outcome")}
    origins = {g["Outcome"]["CollectibleId"]: g for g in gatherings.values() if g["Outcome"].get("CollectibleId")}
    payments = {t["Id"]: t for t in world["Transactions"] if t["Category"] == "Programme facsimile"}
    notes = [h for h in logs.values() if h["Type"] in ("ArchiveSkillPassed", "ArchiveLessonMissed", "ArchiveCopyPaid")]
    observed = set()
    for entry in world["TriggeredEvents"]:
        if entry["DefinitionId"] != ARCHIVE:
            continue
        owner = entry["OrganizationId"]
        source = logs[entry["TriggeringHistoryId"]]
        group, artifact, meeting, witness, pupil = source["RelatedEntityIds"]
        old, new = origins[artifact], gatherings[meeting]
        origin = old["Outcome"]["Participants"]
        current = new["Outcome"]["Participants"]
        start, today = DUE(old["EventDate"]), DUE(new["EventDate"])
        require(owner not in observed and group == owner == old["OrganizationId"] == new["OrganizationId"]
                and source["Type"] == "ArchiveWitnessFound" and source["RestrictedTo"] == [owner]
                and old["Kind"] == new["Kind"] == 0 and old["Outcome"]["Result"] == new["Outcome"]["Result"] == 1
                and new["EventDate"] == entry["TriggeredOn"]
                and today.year-start.year-int((today.month, today.day) < (start.month, start.day)) >= 25
                and [witness, pupil] == entry["EligibleCharacterIds"] and witness in origin and pupil not in origin
                and pupil in current and witness in current, "invalid archive handoff")
        observed.add(owner)
        stats["archive"] += 1
        decision = entry.get("SelectedChoiceId")
        stats["archive_" + (decision or "unanswered")] += 1
        skill = {"make-facsimile": 0, "oral-apprenticeship": 5}.get(decision)
        if skill is None:
            continue
        day = DUE(entry["ResolvedOn"])
        require(0 <= (day-today).days < 7, "late archive answer")
        source_keys = [entry["Id"], owner, source["Id"]]
        if skill == 0:
            paid, = [h for h in notes if h["RelatedEntityIds"][:3] == source_keys and h["Type"] == "ArchiveCopyPaid"]
            tx = payments.pop(paid["RelatedEntityIds"][3])
            require(tx["Amount"] == -35 and tx["Source"] == owner and paid["RestrictedTo"] == [owner]
                    and tx["Date"] == paid["Date"] == entry["ResolvedOn"], "archive charge mismatch")
            notes.remove(paid)
        if (DUE(world["CurrentDate"])-day).days < 21:
            continue
        conclusion, = [h for h in notes if h["RelatedEntityIds"] == source_keys + [witness, pupil]]
        require(conclusion["RestrictedTo"] == [owner] and (DUE(conclusion["Date"])-day).days == 21
                and (conclusion["Type"] == "ArchiveLessonMissed" or skill in people[pupil]["Skills"]),
                "archive skill or deadline mismatch")
        notes.remove(conclusion)
        stats[conclusion["Type"]] += 1
    require(not notes and not payments, "unlinked archive outcome")


def peer_history(world, logs, owner, peer, s):
    """The other pilot organization is always autonomous in these benchmark starts."""
    other = next(g for g in world["Organizations"] if g["Id"] == peer)
    plans = {p["Outcome"]["HistoryId"]: p for p in world["MatchdayPlans"] if p["Outcome"]}
    visits = [p for p in plans.values() if p["OrganizationId"] == peer]
    late = [p for p in visits if season(p["Outcome"]["ResolvedOn"]) >= 45]
    s["peer_visits"] = sum(len(p["Outcome"]["AttendeeIds"]) for p in visits)
    s["late_peer_visits"] = sum(len(p["Outcome"]["AttendeeIds"]) for p in late)
    s["peer_projects"] = sum(g["OrganizationId"] == peer and (g.get("Outcome") or {}).get("Result") == 1
                             for g in world["CommunityEvents"])
    s["peer_cash"] = other["Cash"]
    s["peer_active"] = sum(1 <= i <= 5 for i in other["Members"].values())
    season_ids = {t["Id"]: t for t in world["Seasons"]}
    birth = {p["Id"]: p["BirthDate"] for p in world["Characters"]}
    for note in logs.values():
        ids, kind = note["RelatedEntityIds"], note["Type"]
        if peer not in ids:
            continue
        if kind in ("NpcReturningContingent", "NpcContactFaded") and ids[0] != peer:
            continue
        s["peer_"+kind] += 1
        if kind == "NpcReturningContingent":
            a, b, x, y = [plans[k] for k in ids[4:]]
            require(note["RestrictedTo"] == [peer] and ids[1] == owner
                    and a["OrganizationId"] == b["OrganizationId"] == peer
                    and x["OrganizationId"] == y["OrganizationId"] == owner
                    and a["FixtureId"] == x["FixtureId"] and b["FixtureId"] == y["FixtureId"]
                    and a["FixtureId"] != b["FixtureId"]
                    and ids[3] in a["Outcome"]["AttendeeIds"] and ids[3] in b["Outcome"]["AttendeeIds"]
                    and (set(x["Outcome"]["AttendeeIds"]) & set(y["Outcome"]["AttendeeIds"])) - {ids[3]},
                    "unwitnessed intergroup meeting")
        if kind == "NpcContactFaded":
            _, other_id, league, witness, origin, previous, first, second = ids
            source = logs[origin]
            require(note["RestrictedTo"] == [peer] and other_id == owner and source["Type"] == "NpcReturningContingent"
                    and source["RelatedEntityIds"][:2] == [peer, owner] and source["RelatedEntityIds"][3] == witness
                    and int(note["Date"][:4]) - int(season_ids[previous]["CompletedOn"][:4]) == 1,
                    "faded contact without an earlier meeting and a consecutive season")
            for visit, year in ((plans[first], season_ids[previous]), (plans[second], season_ids[league])):
                require(visit["OrganizationId"] == peer and visit["Venue"] == 1 and visit["Cost"] > 0
                        and visit["FixtureId"] in year["FixtureIds"] and witness in visit["Outcome"]["AttendeeIds"],
                        "faded contact without a travelling witness")
                attended = defaultdict(set)
                for p in plans.values():
                    if p["FixtureId"] in year["FixtureIds"] and p["Outcome"]["AttendeeIds"]:
                        attended[p["OrganizationId"]].add(p["FixtureId"])
                require(attended[owner].isdisjoint(attended[peer]), "faded despite a shared fixture")
        if kind in ("RotaElder", "RotaRetired"):
            member, league, evidence = ids[1:]
            year = season_ids[league]
            p = plans[evidence]
            age = int(note["Date"][:4])-int(birth[member][:4])-int(note["Date"][5:] < birth[member][5:])
            require(note["RestrictedTo"] == [peer] and ids[0] == peer and p["OrganizationId"] == peer
                    and p["Cost"] > 0 and not p.get("Cancellation") and p["FixtureId"] in year["FixtureIds"]
                    and member in p["Outcome"]["AttendeeIds"] and note["Date"] == year["CompletedOn"]
                    and (age >= 65 if kind == "RotaElder" else age >= 75 and p["Venue"] == 0),
                    "unsupported peer retirement")
    for character in world["Relationships"]:
        if character["From"] in other["Members"] and character["To"] in other["Members"]:
            s["member_ties"] += 1
            s["unknown_ties"] += not character["IsKnown"]
    s["private_minutes"] = sum(h.get("RestrictedTo") == [peer] for h in logs.values())
    s["open_disputes"] = sum(f["Kind"] == 2 and f["From"] == peer and not f.get("ResolvedOn")
                             for f in world["RelationshipFacts"])


def measure(row):
    file = Path(row["evidence"])
    require(hashlib.sha256(file.read_bytes()).hexdigest() == row["sha256"], f"changed endpoint {file}")
    # Reuse the independent return-pair audit, including paid visit, change
    # of ground and result, source response, later practice and skill checks.
    s = audit(file, int(row["seed"]))
    with gzip.open(file) as raw:
        world = json.load(raw)
    owner = world["SelectedOrganizationId"]
    peer, = (g["Id"] for g in world["Organizations"] if g["Id"] != owner)
    logs = {h["Id"]: h for h in world["History"]}
    archive(world, logs, s)
    peer_history(world, logs, owner, peer, s)
    selected = [e for e in world["TriggeredEvents"] if e["OrganizationId"] == owner]
    require(len(selected) == int(row["events"]), "trigger count mismatch")
    late = [e for e in selected if 45 <= season(e["TriggeredOn"]) < 50]
    require(len(late) == int(row["recent_events"]), "late count mismatch")
    s.update(late=len(late), dissolved=int(row["stage"] == "Dissolved"),
             quiet=int(not late), no_service=int(not any(e["DefinitionId"] != SERVICE for e in late)),
             quiet_active=int(row["recent_quiet_active"]), active_years=int(row["recent_active"]))
    for e in late:
        s["late_"+e["DefinitionId"]] += 1
    # The prior report used an open-left, closed-right interval. Keep the
    # historical comparison independent of the July–June season bins.
    prior_window = [e for e in selected if e["TriggeredOn"] > "2071-07-01"]
    s["p71_quiet"] = int(not prior_window)
    s["p71_no_service"] = int(not any(e["DefinitionId"] != SERVICE for e in prior_window))
    def recent(day):
        return 45 <= season(day) < 50
    s["late_visits"] = sum(len(p["Outcome"]["AttendeeIds"]) for p in world["MatchdayPlans"]
                           if p["OrganizationId"] == owner and p["Outcome"] and recent(p["Outcome"]["ResolvedOn"]))
    career = world.get("PersonalCareer", {})
    s["late_duties"] = sum(recent(d["Day"]) for d in career.get("Duties", []))
    s["late_personal"] = sum(recent(d["On"]) for d in career.get("Commitments", []))
    s["late_selected_work"] = sum(h["Type"] in ("FanzinePublished", "MuseumExhibitionOpened", "CommunityEventResolved")
                                  and owner in h["RelatedEntityIds"] and recent(h["Date"]) for h in logs.values())
    return s


def load_runs(path):
    runs = {}
    with path.open(newline="", encoding="utf-8") as source:
        for row in csv.DictReader(source):
            if row["year"] != "50":
                continue
            key = row["mode"], row["policy"], int(row["seed"])
            require(key not in runs and row["horizon"] == "50", f"repeated endpoint {key}")
            runs[key] = measure(row)
            print(row["evidence"], "verified", file=sys.stderr, flush=True)
    require(runs, "no 50-year campaigns")
    return runs


def total(sample, key):
    return sum(s[key] for s in sample)


def report(runs, path):
    groups = defaultdict(list)
    for (mode, _, _), s in runs.items():
        groups[mode].append(s)
    matched = [s for (mode, name, seed), s in runs.items() if seed in SEEDS
               and name in (GROUP if mode == "group" else PERSONAL)]
    all_runs = list(runs.values())
    live = [s for s in all_runs if not s["dissolved"]]
    quiet = [s for s in live if s["quiet"]]
    quiet_careers = [s for s in groups.get("personal", []) if s["quiet"] and not s["dissolved"]]
    blocks = [
        "# Phase 7.2 events and social history",
        f"**{len(quiet)} of {len(live)} surviving groups received no invitation in years 46–50.** "
        f"{total(live, 'no_service')} had no invitation apart from possible service milestones. "
        f"{len(all_runs)-len(live)} dissolved endpoints are excluded. The comparison uses one verified 50-year save "
        "per trajectory in the [balance grid](PHASE_72_BALANCE.csv). Short starts cannot establish late activity.",
        "## Late activity",
    ]
    if len(matched) == (len(GROUP)+len(PERSONAL))*len(SEEDS):
        prior = [s for s in matched if not s["dissolved"]]
        blocks.append("For the [Phase 7.1](PHASE_71_BALANCE.md) comparison only, use the same ten policies, seeds "
                      "99 and 2026 and dates after 1 July 2071 through 1 July 2076. The prior 5/18 quiet and "
                      f"13/18 quiet without service invitations compare with {total(prior,'p71_quiet')}/{len(prior)} "
                      f"and {total(prior,'p71_no_service')}/{len(prior)} here. The wider grid changes the policy mix.")
    late_table = []
    for mode, samples in sorted(groups.items()):
        operating = [s for s in samples if not s["dissolved"]]
        late_table.append([mode, len(operating), *(total(operating, key) for key in
                          ("quiet", "no_service", "active_years", "quiet_active", "late", "late_"+SERVICE,
                           "late_dues-review", "late_fixture-reflection", "late_leadership-crisis")),
                           sum(total(operating, "late_"+k) for k in RETURNS), total(operating,"late_"+ARCHIVE)])
    blocks += [table(["Mode", "Live", "Quiet", "Quiet excl. service", "Active seasons", "Quiet active", "Triggers",
                      "Service", "Dues", "Fixture", "Leadership", "Returns", "Archive"], late_table),
               "Elsewhere the last five years cover July 2071 through June 2076. A quiet active season has no "
               "selected-group trigger but contains a visit, publication, exhibition, community project or deployment. "
               f"Across {len(quiet)} quiet surviving runs the group still recorded {total(quiet,'late_visits')} "
               f"person-visits and {total(quiet,'late_selected_work')} publication, exhibition or project records. "
               f"Their peers recorded {total(quiet,'late_peer_visits')} person-visits. "
               f"The {len(quiet_careers)} quiet personal runs logged {total(quiet_careers, 'late_duties')} duties and "
               f"{total(quiet_careers, 'late_personal')} commitments. These counts can overlap. They describe activity, "
               "without estimating how many decisions were interesting or freely chosen.",
               "## Why gaps persist",
               "- [Routine meetings](../../src/Terrace.Simulation/RoutineMeetings.cs) leave the first 31 days alone. "
               "Later dues reviews need at least two eligible members. For unchanged eligibility a 90-day gap, "
               "one introductory follow-up and then a changed receipt or new dispute constrain repeated reviews. "
               "Settled two-way ties, paused collections and outstanding prompts also limit opportunities.\n"
               "- Paid fixture reflections need two eligible attendees including a previously unheard supporter. "
               "A stable two-person group can run out of new witnesses. A larger roster creates opportunities only "
               "when new people actually attend.\n"
               "- [Service](../../src/Terrace.Simulation/GroupServiceDecisions.cs) is limited to player-controlled "
               "groups and documented 10, 25, 40 and 50 year thresholds. Personal careers cannot rely on these "
               "invitations. A tradition or old programme needs an eligible gathering and witnesses. Each of these "
               "two chains can open once per organization. These gates explain possible gaps. The saves contain "
               "no count of each rule's rejected opportunities.",
               "## Consequences across both organizations"]
    social = ("events", "routine", "repeat", "returns", "StandPairTrained", "StandPairCloser", "StandPairMissed",
              "archive", "ArchiveSkillPassed", "ArchiveLessonMissed")
    blocks.append(table(["Mode", "All", "Routine", "Repeat", "Returns", "Trained", "Closer", "Missed practice",
                         "Archive", "Taught", "Missed lesson"], ([mode, *(total(items, k) for k in social)]
                         for mode, items in sorted(groups.items()))))
    blocks.append("A repeated routine has the same ordered eligible list and answer as the preceding occurrence "
                  "for that group and kind. The [pair audit](../../tools/qa/phase71_events.py) traces the earlier answer, "
                  "same witnesses, two paid visits, change of venue and result, and three-season spacing. A partnership "
                  "can settle after 14 days. Training requires a third paid attendance and a retained skill after "
                  "42 days. An invitation can also lapse or be declined.")
    blocks.append(f"The archive decisions included {total(all_runs,'archive_make-facsimile')} purchases, "
                  f"{total(all_runs,'archive_oral-apprenticeship')} oral lessons, "
                  f"{total(all_runs,'archive_keep-filed')} decisions to file the programme and "
                  f"{total(all_runs,'archive_unanswered')} unanswered offers. The verifier links the original collectible "
                  "and shared witness to a cultural gathering at least 25 years later and a new participant. It checks "
                  "the seven-day choice window, any 35-unit receipt and the 21-day result including the taught skill. "
                  "Zero counts leave a branch unobserved by this grid.")
    blocks.append("## Autonomous peer")
    peer = ("CandidateAdmitted", "NpcAwayMemberLeft", "LeadershipSuccession", "NpcSupporterRoleEarned",
            "RotaElder", "RotaRetired", "CommunityTraditionEstablished", "OrganizationDissolved", "OrganizationRevived")
    blocks.append(table(["Mode", "Admissions", "Seat exits", "Successions", "Roles", "Elders", "Retired",
                         "Traditions", "Dissolved", "Revived", "Projects", "Visits"],
                        ([mode, *(total(items, "peer_"+k) for k in peer), total(items, "peer_projects"),
                          total(items, "peer_visits")] for mode, items in sorted(groups.items()))))
    blocks.append("Peer means the other pilot group, including when both councils are autonomous. "
                  f"At year 50 peer roster sizes ranged over {span([s['peer_active'] for s in all_runs])} and "
                  f"cash over {span([s['peer_cash'] for s in all_runs])}. "
                  "Elder and retirement records must name an attendee, a paid visit in the completed season, "
                  "the correct age and a home match for retirement. Retiring from duties keeps the registration. "
                  f"Travel pledges kept / missed were {total(all_runs,'peer_NpcTravelPledgeKept')} / "
                  f"{total(all_runs,'peer_NpcTravelPledgeMissed')}.")
    blocks.append(f"Peer witnesses recognized a returning contingent {total(all_runs,'peer_NpcReturningContingent')} "
                  "times across two shared fixtures. The report verifies both delegations and the private source. "
                  f"{total(all_runs,'peer_NpcContactFaded')} later records show a witness travelling in two seasons "
                  "with no shared fixture. "
                  f"Peer history contained {total(all_runs,'private_minutes')} private minutes. "
                  f"At the endpoint {total(all_runs,'unknown_ties')} of {total(all_runs,'member_ties')} directed ties "
                  f"between people on peer registers were marked unknown. Peers held {total(all_runs,'open_disputes')} "
                  "open grievance facts. Familiarity and visibility alone do not measure "
                  "hostility or cooperation. These same-club starts provide limited evidence for competing clubs, "
                  "poaching organizers, rumours or sustained intergroup grievances.")
    blocks += ["## Reproduction", f"```sh\npython3.11 -B tools/qa/phase72_events.py {path}\n```"]
    return "\n\n".join(blocks) + "\n"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("balance", type=Path)
    args = parser.parse_args()
    data = load_runs(args.balance)
    destination = args.balance.with_name("PHASE_72_EVENTS_REPORT.md")
    destination.write_text(report(data, args.balance), encoding="utf-8")
    print(f"Verified {len(data)} endpoint histories. Wrote {destination}")
