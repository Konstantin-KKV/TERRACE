"""Audit already-generated baseline, observation and decision career horizons.

Use an experiment directory containing the three subfolders described in
docs/production/PHASE_8_TEACHING.md. Reads QA slots only. Output is CSV on stdout.
"""
import csv
from collections import Counter
import gzip
from hashlib import sha256
import json
from pathlib import Path
import sys

if not __debug__:
    raise RuntimeError("Run without -O so that the audit checks apply.")

ROOT = Path(sys.argv[1])
PHASES = ("baseline", "observe", "play")
CHECKPOINTS = (1, 5, 10, 25, 50)
OFFER, TAKEN, PASSED = "TeachingReferral", "TeachingReferralAnswered", "TeachingReferralDeclined"


def inspect_case(route, seed):
    label = f"{route}-{seed}"
    logs = {phase: (ROOT / phase / (label + ".log")).read_text() for phase in PHASES}
    for text in logs.values():
        assert "CAREER HORIZON PASS" in text
        assert text.count("reload=identical") == len(CHECKPOINTS)
    for year in CHECKPOINTS:
        control = None
        for phase in PHASES:
            slot = ROOT / phase / label / f"{route}-{year}.json"
            digest = sha256(slot.read_bytes()).hexdigest()
            assert f"sha256={digest}" in logs[phase]
            with gzip.open(slot) as fp:
                data = json.load(fp)
            now = data["CurrentDate"]
            start = f"{2026 + max(0, year-5)}-07-01"
            assert now == f"{2026+year}-07-01"
            group = data["SelectedOrganizationId"]
            career = data["PersonalCareer"]
            history = data["History"]
            if phase == "baseline":
                control = data
            elif phase == "observe":
                # Removing only the private letters must restore the exact original path.
                clean = {**data, "History": [h for h in history if h["Type"] != OFFER]}
                assert clean == control, (slot, [k for k in clean if clean[k] != control[k]])
            events = [e for e in data["TriggeredEvents"] if e["OrganizationId"] == group and start <= e["TriggeredOn"] < now]
            topics = Counter(h["Description"] for h in history if h["Type"] == OFFER and start <= h["Date"] < now)
            letters = {h["Id"]: h for h in history if h["Type"] == OFFER}
            resolutions = [h for h in history if h["Type"] in (TAKEN, PASSED)]
            assert len(resolutions) == len({r["RelatedEntityIds"][1] for r in resolutions})
            assert not resolutions or phase == "play"
            lessons = {c["RecordId"]["Value"]: c for c in career["Commitments"] if c["Kind"] == 15}
            assert len(lessons) == sum(r["Type"] == TAKEN for r in resolutions)
            for reply in resolutions:
                letter = letters[reply["RelatedEntityIds"][1]]
                assert letter["RestrictedTo"] == reply["RestrictedTo"] == []
                if reply["Type"] == TAKEN:
                    lesson = lessons[reply["RelatedEntityIds"][2]]
                    assert lesson["Hours"] == 2 and lesson["On"] == reply["Date"]
                    assert lesson["Counterpart"]["Value"] == letter["RelatedEntityIds"][3]
            counts = Counter(r["Type"] for r in resolutions if start <= r["Date"] < now)
            def window(prefix):
                return [line.split() for line in logs[phase].splitlines()
                        if line.startswith(prefix + " ") and start <= line.split()[1] < now]
            # PROJECT starts at year 46, so it includes a still-live prior intake.
            earlier = window("PROJECT") if year == 50 else []
            visible = window("LETTER")
            assert all(fields[-1] in letters for fields in visible)
            duties = sum(start <= d["Day"] < now for d in career.get("Duties", []))
            seen = len({fields[-1] for fields in visible})
            yield dict(route=route, seed=seed, phase=phase, year=year, from_date=start, until_exclusive=now,
                       group_events=len(events), event_kinds=" ".join(sorted(set(e["DefinitionId"] for e in events))),
                       direct_y46_50=sum(row[-1] == "requested=True" for row in earlier) if year == 50 else "",
                       voluntary_y46_50=sum(row[-1] == "requested=False" for row in earlier) if year == 50 else "",
                       issued=sum(topics.values()), edition=topics["Edition"], journey=topics["Journey"], archive=topics["Archive"],
                       visible=seen, taught=counts[TAKEN], declined=counts[PASSED], group_duties=duties,
                       commitments=sum(start <= c["On"] < now for c in career["Commitments"]), sha256=digest)


if __name__ == "__main__":
    rows = [row for route in ("press", "historian", "specialist") for seed in (99, 2026)
            for row in inspect_case(route, seed)]
    writer = csv.DictWriter(sys.stdout, fieldnames=rows[0].keys(), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)

# Optional annual output includes all 50 July–June years, not only the
# five-year samples. A blank potential-offer cell means it was not traced.
def annual(rows):
    for endpoint in (r for r in rows if r["year"] == 50):
        phase = endpoint["phase"]
        route = endpoint["route"]
        seed = endpoint["seed"]
        label = f"{route}-{seed}"
        with gzip.open(ROOT / phase / label / f"{route}-50.json") as source:
            data = json.load(source)
        trace = (ROOT / phase / (label + ".log")).read_text().splitlines()
        for year in range(1, 51):
            start, end = f"{2025+year}-07-01", f"{2026+year}-07-01"
            group = [e for e in data["TriggeredEvents"] if e["OrganizationId"] == data["SelectedOrganizationId"]
                     and start <= e["TriggeredOn"] < end]
            notes = Counter(h["Type"] for h in data["History"] if start <= h["Date"] < end)
            pitches = Counter(line.split()[-1] for line in trace if line.startswith("PITCH ") and start <= line.split()[1] < end)
            offers = Counter(h["Description"] for h in data["History"] if h["Type"] == OFFER and start <= h["Date"] < end)
            yield dict(route=route, seed=seed, phase=phase, year=year, from_date=start, until_exclusive=end,
                       group_events=len(group), kinds=" ".join(sorted(set(e["DefinitionId"] for e in group))),
                       direct=pitches["direct"] if phase != "baseline" else "",
                       voluntary=pitches["volunteer"] if phase != "baseline" else "",
                       issued=notes[OFFER], edition=offers["Edition"], journey=offers["Journey"], archive=offers["Archive"],
                       taught=notes[TAKEN], declined=notes[PASSED])


if __name__ == "__main__" and len(sys.argv) > 2:
    years = list(annual(rows))
    with Path(sys.argv[2]).open("x", newline="") as output:
        out = csv.DictWriter(output,fieldnames=years[0].keys(), lineterminator="\n")
        out.writeheader()
        out.writerows(years)
