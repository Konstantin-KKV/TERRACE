"""Generate and independently reconcile paired Phase 7.3 runs in a fresh directory."""
import argparse
import csv
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from phase72_campaigns import PAIR, EXTRA, PERSONAL, run
from phase72_results import trajectory


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('harness', type=Path)
    parser.add_argument('folder', type=Path)
    parser.add_argument('--jobs', type=int, default=2)
    args = parser.parse_args()
    args.folder.mkdir(parents=True, exist_ok=False)
    grid = [(seed, role) for seed in PAIR + EXTRA for role in
            ('expansion', 'decentralized', 'controlled', 'balanced')
            if seed in PAIR or role in ('expansion', 'decentralized')]
    with ThreadPoolExecutor(max_workers=args.jobs) as pool:
        if not all(pool.map(lambda p: run(args.harness, args.folder, *p, personal=PERSONAL), grid)):
            raise SystemExit('One or more campaigns failed')
    fields = ('seed policy year active registered exits successions delivered uncovered unused_paid '
              'attendance excluded cash dues_pauses dues_resumed missed_season_disputes repaired sha256').split()
    with (args.folder / 'checked.csv').open('x') as output:
        writer = csv.DictWriter(output, fieldnames=fields, extrasaction='ignore')
        writer.writeheader()
        for seed, policy in sorted(grid):
            writer.writerows(trajectory(args.folder / f'seed{seed}' / policy, 'phase73'))


if __name__ == '__main__':
    main()
