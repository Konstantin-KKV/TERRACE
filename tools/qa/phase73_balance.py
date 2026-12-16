"""Generate and independently reconcile paired Phase 7.3 runs in a fresh directory."""
import argparse
import csv
import os
import re
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from phase72_campaigns import PAIR, EXTRA, PERSONAL, run
from phase72_results import trajectory


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('harness', type=Path)
    parser.add_argument('folder', type=Path)
    parser.add_argument('--jobs', type=int, default=2)
    parser.add_argument('--personal', choices=('observe', 'accept'),
                        help='count distinct late opportunities, or spend a sample on the first eligible one')
    args = parser.parse_args()
    args.folder.mkdir(parents=True, exist_ok=False)
    grid = [(seed, role) for seed in PAIR + EXTRA for role in
            ('expansion', 'decentralized', 'controlled', 'balanced')
            if seed in PAIR or role in ('expansion', 'decentralized')]
    if args.personal:
        os.environ['TERRACE_QA_CONTRIBUTIONS'] = args.personal
        roles = PERSONAL if args.personal == 'observe' else ('specialist', 'press', 'historian')
        grid = [(seed, role) for seed in PAIR for role in roles]
    with ThreadPoolExecutor(max_workers=args.jobs) as pool:
        if not all(pool.map(lambda p: run(args.harness, args.folder, *p, personal=PERSONAL), grid)):
            raise SystemExit('One or more campaigns failed')
    fields = ('seed policy year active registered exits successions delivered uncovered unused_paid '
              'attendance excluded cash dues_pauses dues_resumed missed_season_disputes repaired sha256').split()
    if args.personal:
        fields = ('seed policy year recent_events duties health family reputation personal_cash '
                  'available_people requests initiatives completed sha256').split()
    with (args.folder / 'checked.csv').open('x') as output:
        writer = csv.DictWriter(output, fieldnames=fields, extrasaction='ignore')
        writer.writeheader()
        for seed, policy in sorted(grid):
            folder = args.folder / f'seed{seed}' / policy
            for row in trajectory(folder, 'phase73'):
                if args.personal and row['year'] == 50:
                    log = folder.with_suffix('.log').read_text()
                    offers = re.findall(r'^PROJECT [0-9-]+ [A-Za-z]+ ([0-9a-f-]+) requested=(True|False)$',
                                        log, re.MULTILINE)
                    row.update(available_people=len({person for person, _ in offers}),
                               requests=len({p for p, invited in offers if invited == 'True'}),
                               initiatives=len({p for p, invited in offers if invited == 'False'}),
                               completed=len(re.findall(r'^TOOK ', log, re.MULTILINE)))
                writer.writerow(row)


if __name__ == '__main__':
    main()
