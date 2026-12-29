"""Reconcile opening away fixtures, stadium layouts and real receipt runs."""
import argparse
import csv
import re
from collections import Counter, defaultdict
from pathlib import Path

PLATES = {"compact-english": 1, "modern-arena": 2, "eastern-europe": 1,
          "balkan-terrace": 1, "italian-curved": 1, "south-american": 3}


def census(lines, totals):
    groups, venues, matches = {}, {}, {}
    for line in lines:
        if not line.startswith("OPENING-GROUND "):
            continue
        _, region, group, fixture, ground, plate, tiers, capacity = line.split()
        if not all(re.fullmatch(r"[a-f0-9]{32}", key) for key in (group, fixture, ground)):
            raise ValueError("Invalid group, fixture or ground")
        if group in groups or PLATES.get(plate) != int(tiers) or int(capacity) <= 0:
            raise ValueError(f"Unexpected or duplicate entry {group}")
        if venues.setdefault(ground, (plate, capacity)) != (plate, capacity):
            raise ValueError(f"Inconsistent plan at {ground}")
        if matches.setdefault(fixture, (region, ground)) != (region, ground):
            raise ValueError(f"Inconsistent fixture {fixture}")
        groups[group] = region, ground, fixture
    if Counter(row[0] for row in groups.values()) != totals:
        raise ValueError("Missing or unexpected opening roster")
    return groups, venues, matches


def trace(lines, venues, matches, fallback=False):
    starts = [line.split() for line in lines if line.startswith("DEPARTURE ")]
    arrivals = [line.split() for line in lines if line.startswith("ARRIVAL ")]
    passes = [line.split() for line in lines if line.startswith(("GODOT HOLD PASS ", "GODOT DEPARTURE PASS "))]
    if len(starts) != 1 or len(arrivals) != 1 or len(passes) != 1 or any("ERROR:" in line for line in lines):
        raise ValueError("Expected one completed launch")
    _, fixture, plate, tiers, image, *_ = arrivals[0]
    region, ground = matches[fixture.replace("-", "")]
    lang = passes[0][3]
    if (starts[0][1] != region or "fixture=" + fixture not in starts[0] or lang not in ("EN", "RU") or
            venues[ground][0] != plate or PLATES[plate] != int(tiers) or
            image != "image=" + ("" if fallback else plate)):
        raise ValueError(f"Wrong native study or territory for {fixture}")
    return region, lang, fixture


def write_report(log, native, target):
    baseline = Path(__file__).resolve().parents[2] / "docs/qa/PHASE_9_COUNTRY_PRINTS.csv"
    with baseline.open(encoding="utf-8") as file:
        totals = {r["circuit"]: int(r["groups"]) for r in csv.DictReader(file)}
    groups, venues, matches = census(log.read_text().splitlines(), totals)
    seen, visited = set(), defaultdict(dict)
    for folder in ("hold", "danube", "rhine", "varzea"):
        for lang in ("ru", "en"):
            lines = (native / (folder + "-" + lang) / "run.log").read_text().splitlines()
            region, locale, fixture = trace(lines, venues, matches)
            if locale.lower() != lang or (region, locale) in seen:
                raise ValueError("Repeated region or wrong language")
            seen.add((region, locale))
            visited[region][locale] = fixture
        if visited[region].get("RU") != visited[region].get("EN"):
            raise ValueError("Unpaired region or opening match")
    absent = (native / "absent/run.log").read_text().splitlines()
    region, lang, fixture = trace(absent, venues, matches, fallback=True)
    if visited[region].get(lang) != fixture:
        raise ValueError("The missing-library run needs the same control")
    with target.open("x", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(["circuit", "groups", "distinct_fixtures", "distinct_grounds", *PLATES,
                         "native_pair_fixture", "missing_kit_locale"])
        for country in sorted(totals):
            local = [(ground, match) for area, ground, match in groups.values() if area == country]
            counts = Counter(venues[g][0] for g, _ in local)
            writer.writerow([country, len(local), len({m for _, m in local}), len({g for g, _ in local}),
                             *(counts[p] for p in PLATES), visited[country].get("RU", ""),
                             lang if country == region else ""])
    print(len(groups), "groups", len(matches), "fixtures", len(venues), "grounds", len(seen), "native + fallback")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("log", type=Path)
    cli.add_argument("native", type=Path)
    cli.add_argument("output", type=Path)
    args = cli.parse_args()
    write_report(args.log, args.native, args.output)
