"""Join actual default campaign identities to verified supplied prints. No image inference."""
import argparse
import csv
from collections import Counter, defaultdict
import json
from pathlib import Path
from uuid import UUID

from phase9_ledger import require


def reconcile(people, originals):
    assigned = {}
    seen = set()
    for item in originals:
        if not item["id"].startswith("P-") or item["assignment"] == "optional private portrait":
            continue
        key = item["id"]
        require(key not in assigned and item["sha256"] not in seen, "Repeated plate or source")
        assigned[key] = item
        seen.add(item["sha256"])
    founders, plates = set(), set()
    regions = defaultdict(list)
    chairs = Counter()
    groups = {}
    for p in people:
        person = str(UUID(p["id"]))
        group = str(UUID(p["group"]))
        circuit = p["circuit"]
        require(person not in founders and isinstance(p["chair"], bool), "Repeated or invalid subject")
        require(groups.setdefault(group, circuit) == circuit, "Ambiguous group")
        founders.add(person)
        chairs[group] += int(p["chair"])
        regions[circuit].append(p)
        if p["sheet"] is None:
            require(p["cell"] is None, "Stray cell")
            continue
        require(p["sheet"] == 17, "Unreviewed source series")
        plate = f'P-{p["cell"]:03d}'
        require(plate in assigned and plate not in plates, "Repeated or unverified default")
        require(assigned[plate]["assignment"] == "fictional founder " + person, "Plate belongs to someone else")
        plates.add(plate)
    require(groups and all(chairs[g] == 1 for g in groups), "Verify vacancies before prioritizing")
    coverage = []
    requests = []
    for key, rows in sorted(regions.items()):
        missing = [r for r in rows if r["sheet"] is None]
        openings = len({r["group"] for r in rows})
        leaders = sum(r["chair"] for r in missing)
        coverage.append([key, openings, len(rows), len(rows)-len(missing), len(missing), leaders])
        for r in missing:
            if r["chair"]:
                requests.append([r["id"], key, r["group"], "256x256 minimum", "monochrome documentary",
                                 "initials on opening chair", "high", "internal review required"])
    return coverage, requests


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("register", type=Path)
    parser.add_argument("prints", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    with args.prints.open(newline="") as stream:
        counts, work = reconcile(json.loads(args.register.read_text()), csv.DictReader(stream))
    args.output.mkdir(parents=True, exist_ok=False)
    for name, headings, data in [
            ("COUNTRY_PRINTS", "circuit groups founders verified_plates initials missing_chairs", counts),
            ("FOUNDER_REQUESTS", "subject circuit group dimensions treatment reason priority status", work)]:
        with (args.output/f"PHASE_9_{name}.csv").open("x", newline="") as stream:
            writer = csv.writer(stream, lineterminator="\n")
            writer.writerow(headings.split())
            writer.writerows(data)
    print("country starts", len(counts), "totals", [sum(col) for col in list(zip(*counts))[1:]])


if __name__ == "__main__":
    main()
