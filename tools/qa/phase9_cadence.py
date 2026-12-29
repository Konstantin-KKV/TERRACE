"""Verify complete cadence traces and print interval rows. No campaign writes."""
import argparse
import csv
import datetime as dt
import gzip
import hashlib
import itertools
import json
import re
import sys
from pathlib import Path


def require(ok, message):
    if not ok:
        raise ValueError(message)


def gap_stats(days):
    lengths = [len(list(r)) for empty, r in itertools.groupby(days, key=lambda x: not x['preferred']) if empty]
    lengths.sort()
    return len(lengths), lengths[len(lengths)//2] if lengths else 0, max(lengths, default=0)


def inspect(root, control=None):
    with (root / 'days.csv').open() as f:
        days = list(csv.DictReader(f))
    with (root / 'checks.csv').open() as f:
        checks = list(csv.DictReader(f))
    log = root.with_suffix('.log').read_text()
    require('CAREER HORIZON PASS' in log and checks and days, f'incomplete {root}')
    seed, route, cadence = (checks[0][k] for k in ('seed', 'route', 'cadence'))
    start = dt.date.fromisoformat(days[0]['date'])
    peak = re.search(r'(\d+) +maximum resident set size', log)
    last = -14
    visits = 0
    for i, d in enumerate(days):
        require(d['day'] == str(i) and d['tick'] == str(visits) and
                dt.date.fromisoformat(d['date']) == start + dt.timedelta(i), f'discontinuous day {i}')
        allowed = set(filter(None, d['available'].split('|')))
        preferred = set(filter(None, d['preferred'].split('|')))
        require(preferred <= allowed and (not d['selection'] or d['selection'] in preferred)
                and ('Ticket' in allowed) == bool(d['ticketMin']), f'offer mismatch on {i}')
        if cadence == 'fixture':
            require(i-last <= 14 and (i-last < 14 or d['visit']=='1') and
                    (d['visit']=='0' or i-last == 14 or int(d['nearby']) > 0), f'fixture cadence {i}')
        else:
            due = i % (7 if cadence == 'week' else 14) == (3 if cadence == 'offset' else 0)
            require(d['visit'] == str(int(due)), f'incorrect schedule on {i}')
        if d['visit'] == '1':
            last = i
            visits += 1
    require(len(days) == int(checks[-1]['days']) and visits == int(checks[-1]['visits']), 'truncated trace')
    require([int(c['years']) for c in checks] == [n for n in (1,5,10,25,50) if n <= int(checks[-1]['years'])],
            'missing check')
    prior = low = 0
    for c in checks:
        y, high = int(c['years']), int(c['days'])
        end = start.replace(year=start.year+y)
        require(c['seed']==seed and c['route']==route and c['cadence']==cadence and
                (end-start).days == high and int(c['visits']) == sum(d['visit']=='1' for d in days[:high]), 'checkpoint')
        slot = root / f'{route}-{y}.json'
        raw = slot.read_bytes()
        require(hashlib.sha256(raw).hexdigest()==c['sha256'] and len(raw)==int(c['bytes']), f'damaged {slot}')
        if control is not None:
            require((control / slot.name).read_bytes() == raw, f'drift at {slot}')
        game = json.loads(gzip.decompress(raw))
        require(game['CurrentDate'] == str(end) and game['FormatVersion']==int(c['format']) and
                game['RandomSeed']==int(seed), f'wrong slot {slot}')
        period = days[low:high]
        sampled = [d for d in period if d['visit']=='1']
        missed = [d for d in sampled if not d['selection']]
        prefix = f'{route} Y{prior+1}-{y} | '
        require(prefix + f'noPreferred={len(missed)} ' in log and prefix + f'samples={len(sampled)} ' in log,
                'trace disagrees with career horizon')
        quiet = [d for d in period if not d['preferred']]
        far = sum(d['nearby']=='0' for d in quiet)
        reserved = sum(d['blocks']=='You have already booked this match.' for d in quiet)
        gaps, median, longest = gap_stats(period)
        start_interval = period[0]['date']
        events = [e for e in game['TriggeredEvents'] if start_interval < e['TriggeredOn'] <= str(end)]
        trips = [t for t in game['PersonalCareer']['Trips'] if start_interval <= t['BookedOn'] < str(end)]
        yield dict(seed=seed,route=route,cadence=cadence,years=f'{prior+1}-{y}',days=len(period),
                   visits=len(sampled),miss=len(missed),empty=sum(not d['available'] for d in sampled),
                   missFar=sum(d['nearby']=='0' for d in missed),
                   policySkip=sum(bool(d['preferred']) for d in missed),
                   preferredDays=len(period)-len(quiet),ticketDays=sum(bool(d['ticketMin']) for d in period),
                   quietFar=far,quietBooked=reserved,quietOther=len(quiet)-far-reserved,
                   retiredDays=sum(int(d['retired']) for d in period),gaps=gaps,medianGap=median,longestGap=longest,
                   booked=len(trips),spend=sum(float(t['Cost']) for t in trips),events=len(events),
                   uniqueEventDefs=len(set(str(e['DefinitionId']) for e in events)),
                   elapsedMs=c['elapsedMs'],loadMs=c['loadMs'],saveMs=c['saveMs'],bytes=c['bytes'],
                   processPeak=peak[1] if peak else c['peakBytes'] or '')
        prior,low=y,high


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('paths',type=Path,nargs='+')
    parser.add_argument('--control',type=Path,help='Exact uninstrumented saves for a single matching schedule.')
    args = parser.parse_args()
    if args.control and len(args.paths)!=1:
        parser.error('one run per control comparison')
    rows = [row for folder in args.paths for row in inspect(folder,args.control)]
    writer = csv.DictWriter(sys.stdout, fieldnames=rows[0],lineterminator='\n')
    writer.writeheader()
    writer.writerows(rows)
