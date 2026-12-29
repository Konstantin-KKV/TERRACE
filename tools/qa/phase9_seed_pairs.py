"""Pair pilot travel/crew daily observations with fixture identities and results."""
import argparse
import csv
import gzip
import json
import sys
from pathlib import Path

from phase9_cadence import inspect, require


def read_case(folder, seed, route, cadence, years):
    points = list(inspect(folder))
    interval = next((p for p in points if int(p['years'].split('-')[1]) == years), None)
    require(interval and (int(interval['seed']), interval['route'], interval['cadence']) ==
            (seed, route, cadence), f'wrong case {folder}')
    with gzip.open(folder / f'{route}-{years}.json') as f:
        world = json.load(f)
    with (folder / 'days.csv').open() as f:
        days = [d for d in csv.DictReader(f) if d['date'] < world['CurrentDate']]
    require(len(days) == sum(p['days'] for p in points[:points.index(interval)+1]), 'wrong window')
    return days, world


def contrast(left, right):
    a, first = left
    b, second = right
    require(first['RandomSeed'] != second['RandomSeed'], 'duplicate seed')
    require(first['CurrentDate'] == second['CurrentDate'] and len(a) == len(b) > 0
            and all(x['date'] == y['date'] for x, y in zip(a, b)), 'unaligned dates')

    def schedule(world):
        slots = {}
        for f in world['Fixtures']:
            key = tuple(f[k] for k in ('Id', 'Date', 'HomeClubId', 'AwayClubId'))
            require(key not in slots, 'duplicate fixture')
            r = f['Result']
            slots[key] = (r['HomeGoals'], r['AwayGoals']) if r is not None else None
        return slots

    fx, fy = schedule(first), schedule(second)
    common = fx.keys() & fy.keys()
    played = [k for k in common if fx[k] is not None and fy[k] is not None]
    changes = {key: sum(x[key] != y[key] for x, y in zip(a, b))
               for key in ('available', 'preferred', 'selection', 'balance')}
    return dict(days=len(a), changedDays=sum(x != y for x, y in zip(a, b)), **changes,
                paired=len(common), unpaired=len(fx.keys() ^ fy.keys()), bothPlayed=len(played),
                changedScore=sum(fx[k] != fy[k] for k in played),
                changedResolution=sum((fx[k] is None) != (fy[k] is None) for k in common))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('root', type=Path)
    parser.add_argument('--seeds', type=int, nargs=2, default=(99, 2026))
    parser.add_argument('--years', type=int, default=25)
    args = parser.parse_args()
    rows = []
    for route in ('travel', 'crew'):
        for cadence in ('fortnight', 'week', 'offset', 'fixture'):
            pair = [read_case(args.root / f'{s}-{route}-{cadence}', s, route, cadence, args.years)
                    for s in args.seeds]
            rows.append(dict(left=args.seeds[0], right=args.seeds[1], route=route, cadence=cadence,
                             years=args.years, **contrast(*pair)))
    writer = csv.DictWriter(sys.stdout, fieldnames=rows[0], lineterminator='\n')
    writer.writeheader()
    writer.writerows(rows)


if __name__ == '__main__':
    main()
