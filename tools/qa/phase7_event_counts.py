"""Audit Phase 7 career endpoints. Print Markdown only after every requested file passes."""
from argparse import ArgumentParser
from collections import Counter
from contextlib import redirect_stdout
from datetime import date
import gzip
import io
import json
from pathlib import Path

MATCHED = "passive travel council handover defer crew household".split()
ROUTINE = {"dues-review": 90, "fixture-reflection": 42}
PROJECT = "tradition-project-v1"
CUSTODY = "archive-custody-v1"
PAID = {"depot-drive": (1, 60), "five-a-side": (2, 65)}


def gap(end, start):
    return (date.fromisoformat(end) - date.fromisoformat(start)).days


def audit_custody(world, history, counts, check):
    meetings = {m["Id"]: m for m in world["CommunityEvents"]}
    books = {b["Id"]: b for b in world["Collectibles"]}
    characters = {c["Id"]: c for c in world["Characters"]}
    charges = {t["Id"]: t for t in world["Transactions"] if t["Category"] == "Programme facsimile"}
    owners = set()
    for e in world["TriggeredEvents"]:
        if e["DefinitionId"] != CUSTODY:
            continue
        org, source, answer = e["OrganizationId"], e["TriggeringHistoryId"], e["SelectedChoiceId"]
        witness, learner = e["EligibleCharacterIds"]
        origin = history[source]
        owner, book_id, meeting, elder, younger = origin["RelatedEntityIds"]
        book = books[book_id]
        first, later = meetings[book["SourceEventId"]], meetings[meeting]
        check(org not in owners and org == owner == book["OwnerId"] == first["OrganizationId"] == later["OrganizationId"]
              and origin["Type"] == "ArchiveWitnessFound" and origin["RestrictedTo"] == [org]
              and first["Kind"] == later["Kind"] == 0 and first["Outcome"]["CollectibleId"] == book_id
              and first["EventDate"] == book["AcquiredOn"] and later["EventDate"] == e["TriggeredOn"]
              and (int(book["AcquiredOn"][:4]) + 25, book["AcquiredOn"][5:]) <=
                  (int(later["EventDate"][:4]), later["EventDate"][5:]), "wrong archive provenance")
        check(witness == elder and learner == younger and witness in first["Outcome"]["Participants"]
              and learner not in first["Outcome"]["Participants"]
              and {witness, learner} <= set(later["Outcome"]["Participants"]), "invalid witness pair")
        owners.add(org)
        counts["late custody"] += int(e["TriggeredOn"] > "2051-07-01")
        rows = [h for h in history.values() if e["Id"] in h["RelatedEntityIds"]]
        check(all(h["RestrictedTo"] == [org] for h in rows), "public custody record")
        paid = [h for h in rows if h["Type"] == "ArchiveCopyPaid"]
        check(len(paid) == int(answer == "make-facsimile"), "incorrect copy receipt count")
        if paid:
            payment = charges.pop(paid[0]["RelatedEntityIds"][3])
            check(payment["Source"] == org and payment["Amount"] == -35 and
                  payment["Date"] == paid[0]["Date"] == e["ResolvedOn"], "incorrect copy cost")
            counts["print cost"] -= payment["Amount"]
        skill = {"make-facsimile": 0, "oral-apprenticeship": 5}.get(answer)
        result = [h for h in rows if h["Type"] in ("ArchiveSkillPassed", "ArchiveLessonMissed")]
        due = skill is not None and gap(world["CurrentDate"], e["ResolvedOn"]) >= 21
        check(len(result) == int(due), "missing or unexpected lesson")
        if due:
            check(gap(result[0]["Date"], e["ResolvedOn"]) == 21 and
                  result[0]["RelatedEntityIds"] == [e["Id"], org, source, witness, learner]
                  and (result[0]["Type"] == "ArchiveLessonMissed" or skill in characters[learner]["Skills"]),
                  "invalid lesson or lost skill")
    check(not charges and counts["ArchiveWitnessFound"] == len(owners), "unlinked archive receipts")


def audit(path, seed, prior):
    def check(condition, reason):
        if not condition:
            raise ValueError(f"{path} — {reason}")

    with path.open("rb") as stream:
        world = json.load(gzip.GzipFile(fileobj=stream) if stream.peek(2)[:2] == b"\x1f\x8b" else stream)
    career = world["PersonalCareer"]
    check(world["RandomSeed"] == seed and world["CurrentDate"] == "2076-07-01"
          and career["StartedOn"] == "2026-07-01" and career["IsPersonalMode"]
          and career.get("Opening") == {"press": 1, "recovery": 2}.get(path.parent.name)
          and career["CharacterId"]["Value"] == "30000000-0000-0000-0000-000000000004", "wrong endpoint")
    history = {h["Id"]: h for h in world["History"]}
    payments = [t for t in world["Transactions"] if t["Category"] == "Community event"]
    tx = {t["Id"]: t for t in payments}
    check(len(tx) == len(payments), "duplicate community payment")
    definitions = {d["Id"]: {o["Id"] for o in d["Choices"]} for d in world["EventDefinitions"]}
    counts = Counter(h["Type"] for h in world["History"])
    counts["runs"] = 1
    records = Counter((h["Type"], h["Date"], *h["RelatedEntityIds"]) for h in world["History"]
                      if h["Type"] in {"EventTriggered", "EventResolved", "EventSuperseded"})
    first = {}
    seen, causes, previous, paid, offers = set(), set(), {}, {}, set()
    for e in world["TriggeredEvents"]:
        kind, org, source = e["DefinitionId"], e["OrganizationId"], e["TriggeringHistoryId"]
        when, answer, people = e["TriggeredOn"], e["SelectedChoiceId"], e["EligibleCharacterIds"]
        key = (kind, org)
        check(e["Id"] not in seen and (key, source) not in causes, "duplicate trigger")
        check(history[source]["Date"] == when and kind in definitions, "invalid origin")
        check(answer is None or (answer in definitions[kind] and e["ResolvedOn"]), "invalid choice")
        records["EventTriggered", when, e["Id"], org, source] -= 1
        if e["ResolvedOn"]:
            action = "EventResolved" if answer else "EventSuperseded"
            records[action, e["ResolvedOn"], e["Id"], org, source] -= 1
        first[kind] = min(first.get(kind, when), when)
        seen.add(e["Id"])
        causes.add((key, source))
        counts["triggers"] += 1
        counts[kind] += 1
        counts[answer or ("closed" if e["ResolvedOn"] else "pending")] += 1
        if kind in ROUTINE:
            last = previous.get(key)
            same = last and people == last["EligibleCharacterIds"]
            counts["repeat"] += int(bool(same and answer and answer == last["SelectedChoiceId"]))
            if gap(when, world["History"][0]["Date"]) >= 31:
                if len(people) < 2:
                    counts["solo"] += 1
                elif same and last["ResolvedOn"] and gap(when, last["ResolvedOn"]) < ROUTINE[kind]:
                    counts["early"] += 1
            previous[key] = e
        elif kind == PROJECT:
            check(org not in offers and history[source]["Type"] == "CommunityTraditionEstablished"
                  and history[source]["RelatedEntityIds"][0] == org, "invalid invitation")
            offers.add(org)
            if answer:
                check(0 <= gap(e["ResolvedOn"], when) < 7, "late project answer")
            if answer in PAID:
                paid[e["Id"]] = e
    check(not any(records.values()), "unmatched event history")
    check(prior or not (counts["solo"] or counts["early"]), "routine cooldown failed")
    counts["late leadership"] = int(first.pop("leadership-crisis", "") > "2051-07-01")
    counts["late"] = int(any(when > "2051-07-01" for when in first.values()))
    for item in world["CommunityEvents"]:
        org, day = item["OrganizationId"], item["ScheduledOn"]
        record = history[item["SchedulingHistoryId"]]
        check(record["Type"] == "CommunityEventScheduled" and record["Date"] == day, "wrong scheduling record")
        receipt = record["RelatedEntityIds"]
        charge = tx.pop(item["TransactionId"])
        check(receipt[:3] == [item["Id"], org, charge["Id"]] and charge["Date"] == day
              and charge["Source"] == org and charge["Amount"] == -item["Cost"], "incorrect charge")
        project = len(receipt) == 6 and receipt[4] in seen
        if project:
            e = paid.pop(receipt[4])
            check(receipt[3] == e["TriggeringHistoryId"] and receipt[5] in e["EligibleCharacterIds"]
                  and e["OrganizationId"] == org and e["ResolvedOn"] == day and gap(item["EventDate"], day) == 14
                  and (item["Kind"], item["Cost"]) == PAID[e["SelectedChoiceId"]], "booking mismatch")
            counts["spend"] += item["Cost"]
        outcome = item["Outcome"]
        check(bool(outcome) == (item["EventDate"] <= world["CurrentDate"]), "missing or premature result")
        if outcome:
            result = history[outcome["HistoryId"]]
            check(result["Type"] == "CommunityEventResolved" and result["Date"] == outcome["Date"] == item["EventDate"]
                  and result["RelatedEntityIds"] == [item["Id"], org], "invalid delivery")
            name = ("stories", "drives", "cups")[item["Kind"]]
            counts[name if outcome["Result"] == 1 else "short"] += 1
            if project:
                counts["delivered" if outcome["Result"] == 1 else "failed"] += 1
                counts[name + " impact"] += outcome["Impact"]
    check(not paid and not tx, "unlinked booking or payment")
    audit_custody(world,history,counts,check)
    return counts


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="Local-TERRACE/phase7-verified")
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--prior-only", action="store_true")
    modes.add_argument("--refresh", action="store_true", help="Update the generated section of the coverage document")
    args = parser.parse_args()
    prior = args.root.parent / "phase7-play"
    cohorts = [("Prior", {2026: prior / "civic", 99: prior / "civic99"}, MATCHED)]
    if not args.prior_only:
        current = {seed: args.root / f"seed{seed}" for seed in (2026, 99)}
        cohorts += [("Current", current, MATCHED), ("Press", current, ["press"]), ("Recovery", current, ["recovery"])]
    totals = {}
    for name, roots, policies in cohorts:
        totals[name] = Counter()
        for seed, folder in roots.items():
            for policy in policies:
                totals[name].update(audit(folder / policy / f"{policy}-50.json", seed, name == "Prior"))

    if args.refresh:
        report = Path(__file__).resolve().parents[2] / "docs/production/PHASE_7_EVENT_COVERAGE.md"
        marker = "<!-- generated event counts -->"
        prefix, _ = report.read_text(encoding="utf-8").split(marker)
        with redirect_stdout(io.StringIO()) as output:
            render(totals)
        report.write_text(prefix + marker + "\n" + output.getvalue(), encoding="utf-8")
    else:
        render(totals)


def render(totals):
    if "Current" in totals:
        old, new = totals["Prior"], totals["Current"]
        routines = sum(new[k] for k in ROUTINE)
        print(f"\nAcross 14 matched careers the number of triggers changed from {old['triggers']:,} "
              f"to {new['triggers']:,} ({new['triggers'] / old['triggers'] - 1:+.1%}). "
              f"Same-roster routine repeats changed from {old['repeat']:,} to {new['repeat']:,}.")
        if routines:
            print(f"Of {routines:,} current routine meetings, {new['repeat'] / routines:.1%} repeated the "
                  f"previous participants and answer. Outside leadership, {new['late']} of 14 careers "
                  "introduced another trigger type after year 25.")
        if new[PROJECT] and new[PROJECT] == new["depot-drive"]:
            print("Every matched invitation led to a depot drive. The autonomous sample leaves the "
                  "cup and reserve branches of this decision untested.")

    def table(title, rows):
        print(f"\n### {title}\n")
        print("| Measure | " + " | ".join(totals) + " |")
        print("|---|" + "---:|" * len(totals))
        for label, key in rows:
            print(f"| {label} | " + " | ".join(f"{c[key]:,}" for c in totals.values()) + " |")

    table("Triggered decisions", [
        ("Careers", "runs"), ("All triggers", "triggers"), ("Dues reviews", "dues-review"),
        ("Fixture reflections", "fixture-reflection"), ("Leadership crises", "leadership-crisis"),
        ("Programme custody offers", CUSTODY), ("Programme offers after year 25", "late custody"),
        ("Tradition invitations", PROJECT), ("Closed without choice", "closed"), ("Pending", "pending"),
        ("Careers with first leadership crisis after year 25", "late leadership"),
        ("Careers with another new trigger type after year 25", "late"),
        ("Routine repeats with same people and answer", "repeat"),
        ("After grace period, fewer than two people", "solo"), ("After grace period, too soon", "early")])
    table("Answers and delayed consequences", [
        ("Transparent accounts", "keep-transparent"), ("Record only", "record-only"),
        ("Shared support", "share-support"), ("Keep distance", "keep-distance"),
        ("Succession", "elect-successor"), ("Renewed confidence", "renew-confidence"),
        ("Kept reserve", "keep-reserve"), ("Drive bookings", "depot-drive"), ("Cup bookings", "five-a-side"),
        ("Project charges in cash units", "spend"), ("Completed projects", "delivered"),
        ("Understaffed projects", "failed"), ("Project food parcels", "drives impact"),
        ("Project team performance total", "cups impact"), ("Facsimiles", "make-facsimile"),
        ("Oral apprenticeships", "oral-apprenticeship"), ("Kept in files", "keep-filed"),
        ("Printing charges", "print cost"), ("Skills passed after 21 days", "ArchiveSkillPassed"),
        ("Lessons missed", "ArchiveLessonMissed")])
    table("World records and automatic outcomes", [
        ("Dues receipts", "MembershipIncome"), ("Fixture results", "FixtureResult"),
        ("New traditions", "CommunityTraditionEstablished"), ("Completed story evenings", "stories"),
        ("Completed food drives", "drives"), ("Completed cups", "cups"), ("Understaffed gatherings", "short"),
        ("Leadership successions", "LeadershipSuccession"), ("Away departures", "NpcAwayMemberLeft"),
        ("Seat given", "NpcAwaySeatGiven"), ("Seat kept", "NpcAwaySeatKept"), ("Contacts faded", "NpcContactFaded")])


if __name__ == "__main__":
    main()
