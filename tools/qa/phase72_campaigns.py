"""Incremental Phase 7.2 comparison. One independent save lineage per seed and policy."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from phase71_campaigns import run

PAIR = (99, 2026)
EXTRA = (17, 43, 73, 137, 313, 509, 827, 1403)
PERSONAL = ("passive", "council", "household", "specialist", "historian", "regular", "comeback", "press", "recovery")
SENSITIVE = ("expansion", "decentralized", "controlled", "balanced")
GROUP = SENSITIVE + ("creative", "travelclub", "community", "conservative", "heritage", "neglect",
                      "rebuild", "consolidate", "pivot", "studio")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("harness", type=Path)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--jobs", type=int, default=3)
    parser.add_argument("--grid", choices=("group", "personal", "repeat", "pair", "extra"), default="group")
    args = parser.parse_args()
    pairs = []
    if args.grid in ("group", "pair", "repeat"):
        pairs.extend((seed, role) for role in GROUP for seed in PAIR)
    if args.grid in ("group", "extra"):
        pairs.extend((seed, role) for role in SENSITIVE for seed in EXTRA)
    if args.grid in ("personal", "repeat"):
        pairs.extend((seed, role) for role in PERSONAL for seed in PAIR)
    args.folder.mkdir(parents=True, exist_ok=False)
    with ThreadPoolExecutor(max_workers=args.jobs) as executor:
        results = list(executor.map(lambda pair: run(args.harness, args.folder, *pair, personal=PERSONAL), pairs))
    return 0 if all(results) else 1


if __name__ == "__main__":
    raise SystemExit(main())
