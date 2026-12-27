"""Compare equivalent handover and identity runs from --career-horizon 50."""

import argparse
import gzip
import json
from pathlib import Path


def load(root, route, year):
    with gzip.open(root / f"{route}-{year}.json", "rt", encoding="utf-8") as file:
        return json.load(file)


def compare(control, personal, year):
    def require(ok, message):
        if not ok:
            raise ValueError(f"Year {year}: {message}")

    keys = control.keys()
    require(keys == personal.keys(), "different campaign sections")
    require({k for k in keys if control[k] != personal[k]} ==
            {"FormatVersion", "PersonalCareer", "History"}, "campaign state changed")
    a, b = control["PersonalCareer"], personal["PersonalCareer"]
    require(b.keys() - a.keys() == {"Descriptions", "Identity", "Names", "Portraits", "Sharing"},
            "unexpected private fields")
    require(all(b.get(k) == v and k in b for k, v in a.items()), "original career changed")
    original, edited = control["History"], personal["History"]
    old_ids = {row["Id"] for row in original}
    require(len({row["Id"] for row in edited}) == len(edited), "repeated record")
    require([row for row in edited if row["Id"] in old_ids] == original, "original timeline changed")
    expected = 3 if year < 10 else 5
    require(len(edited) == len(original) + expected, "wrong number of personal changes")
    print(f"Y{year}: preserved {len(original)} original records, {expected} private additions")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("handover", type=Path)
    parser.add_argument("identity", type=Path)
    args = parser.parse_args()
    for year in (1, 5, 10, 25, 50):
        compare(load(args.handover, "handover", year), load(args.identity, "identity", year), year)
