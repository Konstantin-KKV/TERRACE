"""Verify native journal and matchday reopen observations. One row per target entry."""
import argparse
import ast
import csv
import re
import struct
import sys
from pathlib import Path

from phase9_routes import expect


def inspect(case, folder):
    name, other = (('read-career-path','read-day') if case == 'long'
                   else ('nav-matchday','nav-overview'))
    log = (folder/'run.log').read_text()
    expect('ERROR:' not in log and re.search(r'GODOT (?:FRESH|BALANCE) PASS', log), f'failed run {folder}')
    opened, = re.findall(r'^P9 OPEN (\d+) ([\d-]+) v([\d.]+) \((\d+), (\d+)\) (RU|EN) ([0-9a-f]{64})$',log,re.M)
    expect(f'P9 REOPEN PASS {name} {opened[6]}' in log, 'changed slot')
    pages = re.findall(r'^P9 FRAME (\S+) (\d+) ([\d.]+) ([\d.]+) (\[.*\])$',log,re.M)
    expect([p[0] for p in pages] == [name, other]*4+[name], 'incomplete returns')
    for i, (target, latency, static, video, series) in enumerate(pages,1):
        with (folder/f'{i:02}-{target}.png').open('rb') as f:
            header=f.read(24)
        expect(header[:8]==b'\x89PNG\r\n\x1a\n' and struct.unpack('>II',header[16:])==tuple(map(int,opened[3:5])),
               f'wrong screenshot size at {target}')
        values=ast.literal_eval(series)
        expect(len(values)>=20 and all(type(v) is int and v>0 for v in values),'empty frame sample')
        if target != name:
            continue
        yield dict(series=folder.parent.parent.name, run=folder.parent.name, page=name, entry=(i+1)//2,
                   date=opened[1], locale=opened[5], size='x'.join(opened[3:5]), source=opened[6],
                   inputUs=latency, intervalMaxUs=max(values), staticBytes=int(float(static)),
                   videoBytes=int(float(video)))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('paths', type=Path, nargs='+')
    args=parser.parse_args()
    rows=[row for folder in args.paths for case in ('long','group') for row in inspect(case,folder/case)]
    for name in {r['page'] for r in rows}:
        expect(len({(r['source'], r['size'], r['locale']) for r in rows if r['page']==name})==1,
               'mixed sources, sizes or languages')
    writer=csv.DictWriter(sys.stdout, fieldnames=rows[0],lineterminator='\n')
    writer.writeheader()
    writer.writerows(rows)
