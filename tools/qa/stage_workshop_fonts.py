"""Stage six unmodified WOFF faces from the private prototype for the local art preview."""
from pathlib import Path
import argparse, hashlib, zipfile

def stage(archive, library):
    dest = library / 'workshop-type'
    dest.mkdir(exist_ok=True)
    with zipfile.ZipFile(archive) as kit:
        for face, weight in [('oswald',600), ('ibm-plex-mono',500), ('ibm-plex-sans',600)]:
            for script in ('latin','cyrillic'):
                stem = f'{face}-{script}-{weight}-normal-'
                member, = [name for name in kit.namelist()
                           if Path(name).name.startswith(stem) and name.endswith('.woff')]
                if kit.getinfo(member).file_size > 262144:
                    raise ValueError('Oversized font')
                data = kit.read(member)
                path = dest / f'{face}-{script}.woff'
                if path.exists() and path.read_bytes() != data:
                    raise FileExistsError(path)
                if not path.exists():
                    path.write_bytes(data)
                print(path.name, hashlib.sha256(data).hexdigest())
if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('library', type=Path)
    args = parser.parse_args()
    stage(args.archive, args.library)
