"""Verify isolated local practice traces. Only aggregate QA labels and numeric counters are accepted."""
import argparse
import csv
import re
import sys
from pathlib import Path

from phase9_routes import expect

LINE = re.compile(r'^P9 LESSON (career|join|council|finance|match|relations) '
                  r'(Start|Opening|Restored|Unavailable|Progress|Complete|MissedPrint|Locate|Saved|SaveFailed|ExitIncomplete|ExitComplete|Interrupted)'
                  r' step=(\d+) ms=(\d+) clicks=(\d+) keys=(\d+) presses=(\d+) returns=(\d+)$')


def observe(text):
    visit = None
    module = None
    for line in text.splitlines():
        if not line.startswith('P9 LESSON'):
            continue
        match = LINE.fullmatch(line)
        expect(match is not None, 'unexpected trace field')
        key, action, step, *counters = match.groups()
        step, values = int(step), tuple(map(int, counters))
        if action in ('Start','Opening'):
            expect(visit is None and not step and not any(values[1:]), 'overlap or nonempty start')
            expect(module in (None,key), 'mixed modules')
            module = key
            visit = dict(module=key, start=action, recovered=0, failed=0, progress=0, guides=0,
                         missed=0, completed=0, saved=0, saveFailures=0)
            last, position = values, 0
            ready = action == 'Start'
        expect(visit is not None and key == module and all(a <= b for a,b in zip(last,values)),
               'missing start or counter regression')
        if action == 'Restored':
            expect(not ready and not visit['failed'], 'unrequested recovery')
            visit['recovered'] = 1
            ready, position = True, step
        elif action == 'Unavailable':
            expect(not ready, 'unexpected recovery failure')
            visit['failed'] = 1
        elif action == 'Progress':
            expect(ready and not visit['completed'] and step == position+1, 'skipped or stale step')
            visit['progress'] += 1
            position = step
        elif action in ('Locate','MissedPrint','Complete','Saved','SaveFailed'):
            expect(ready and position==step, 'interaction outside active step')
            field = dict(Locate='guides',MissedPrint='missed',Complete='completed',Saved='saved',
                         SaveFailed='saveFailures')[action]
            visit[field] += 1
            expect(visit['missed'] <= 1 and visit['completed'] <= 1, 'repeated signal')
        elif action in ('ExitComplete','ExitIncomplete','Interrupted'):
            expect(not visit['failed'] or not visit['saved'], 'bad restore overwritten')
            if action != 'Interrupted' and ready:
                expect(visit['saved'] and position==step, 'missing checkpoint')
            if action == 'ExitComplete':
                expect(visit['completed'] or visit['recovered'], 'completion without evidence')
            yield dict(**visit, end=action, lastStep=step, ms=values[0], clicks=values[1], keys=values[2],
                       presses=values[3], returns=values[4])
            visit = None
        last = values
    expect(module and visit is None, 'absent or unfinished visit')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('paths', type=Path, nargs='+')
    args = parser.parse_args()
    outputs = []
    for path in args.paths:
        log = (path/'run.log').read_text()
        expect(re.search(r'^GODOT .*PASS', log, re.M) and 'ERROR:' not in log, f'failed route {path}')
        visits = list(observe(log))
        for index, row in enumerate(visits, 1):
            outputs.append(dict(case=path.name, visit=index, **row))
    writer=csv.DictWriter(sys.stdout, fieldnames=outputs[0],lineterminator='\n')
    writer.writeheader()
    writer.writerows(outputs)
