"""Compare a native no-browse control with the same campaign after RU and EN route sweeps."""
import argparse
import ast
import datetime
import math
import re
import struct
from pathlib import Path


def expect(ok, explanation):
    if not ok:
        raise ValueError(explanation)


def read(folder):
    log = (folder/'run.log').read_text()
    expect('ERROR:' not in log and re.search(r'GODOT (?:FRESH|BALANCE) PASS', log), f'failed run {folder}')
    opened, = re.findall(r'^P9 OPEN (\d+) ([\d-]+) v([\d.]+) \((\d+), (\d+)\) (RU|EN) ([0-9a-f]{64})$',log,re.M)
    final, = re.findall(r'^P9 RESULT ([\d-]+) ([\d.]+) ([0-9a-f]{64}) (\d+)$',log,re.M)
    expect(datetime.date.fromisoformat(final[0])-datetime.date.fromisoformat(opened[1])==datetime.timedelta(days=1),
           'expected one day')
    pages = re.findall(r'^P9 FRAME (\S+) (\d+) ([\d.]+) ([\d.]+) (\[.*\])$',log,re.M)
    expect(len(pages)==int(final[-1])==len(list(folder.glob('*.png'))),'capture mismatch')
    frames=[]
    for i, (name, latency, static, video, series) in enumerate(pages,1):
        with (folder/f'{i:02}-{name}.png').open('rb') as f:
            header=f.read(24)
        expect(header[:8]==b'\x89PNG\r\n\x1a\n' and struct.unpack('>II',header[16:])==tuple(map(int,opened[3:5])),
               f'wrong screenshot size at {name}')
        values=ast.literal_eval(series)
        expect(len(values)>=20 and all(type(v) is int and v>0 for v in values),'empty frame sample')
        frames.extend(values)
    if frames:
        frames.sort()
        percentiles = [frames[math.ceil(q*len(frames))-1]/1000 for q in (.50,.95,.99,1)]
        print(opened[5],opened[3]+'x'+opened[4],len(pages),opened[0],len(frames),*percentiles,
              max(int(float(p[2])) for p in pages),max(int(float(p[3])) for p in pages))
    return (opened[1:3],opened[-1],final[:3]), opened[5], [p[0] for p in pages]


def compare(control, russian, english):
    target,_,nothing=read(control)
    replay,ru,left=read(russian)
    again,en,right=read(english)
    expect(not nothing and replay==again==target,'divergent start or next day')
    expect((ru,en)==('RU','EN') and left==right and len(left)==len(set(left)),'different locale routes')
    basic={'nav-'+s for s in 'overview group matchday relationships culture museum world records'.split()}
    personal={'read-'+s for s in ('career-path day duties personal-money travel-book ticket-box shirt-counter '
                                  'reporting city-life sport membership personal-log annual personal-profile').split()}
    expect((basic<=set(left) and len(left)>=30) or set(left)==personal,'incomplete sweep')
    print('MATCH',target[2][0],target[2][2])


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    for name in ('control','ru','en'):
        ap.add_argument(name,type=Path)
    args=ap.parse_args()
    compare(args.control,args.ru,args.en)
