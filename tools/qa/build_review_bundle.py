"""Publish an offline index of actual local Godot captures and verified state-matched comparisons."""
import argparse
import hashlib
import html
import json
from pathlib import Path
import re
import shutil
import struct
from urllib.parse import quote


def comparison(folder):
    log = folder / "route.log"
    if not log.exists():
        return None
    for line in log.read_text(encoding="utf-8").splitlines():
        if line.startswith("DESIGN COMPARISON "):
            return json.loads(line.removeprefix("DESIGN COMPARISON "))
    return None


def inspect(path):
    with path.open("rb") as stream:
        header = stream.read(24)
        if header[:8] != b"\x89PNG\r\n\x1a\n" or header[12:16] != b"IHDR":
            raise ValueError(f"Bad PNG header: {path}")
        width, height = struct.unpack(">II", header[16:24])
        stream.seek(0)
        return width, height, hashlib.file_digest(stream, "sha256").hexdigest()


def generate(root, previous, revision):
    records = []
    sections = []
    for dirname, title in (("screens", "Кампания"), ("screens-detailed", "Досье, коллекции и карта"),
                           ("screens-special", "Штаб, матч, мастерская и компоненты")):
        folder = root / dirname
        if not folder.exists():
            continue
        figures = []
        for path in sorted(folder.rglob("*.png")):
            relative = path.relative_to(root)
            width, height, digest = inspect(path)
            language = next((p for p in relative.parts if p in ("en", "ru")), None)
            if language is None:
                marker = re.search(r"[-_](ru|en)(?:[-_.]|$)", str(relative))
                language = marker.group(1) if marker else None
            before = None
            state = None
            if dirname == "screens" and len(relative.parts) == 5:
                _, size, _, scene, filename = relative.parts
                old = previous / size / language / ("editorial" if scene == "environment" else scene) / filename
                state = comparison(path.parent)
                if old.is_file() and state is not None and comparison(old.parent) == state and inspect(old)[:2] == (width, height):
                    dest = root / "baseline/screens" / old.relative_to(previous)
                    dest.parent.mkdir(parents=True, exist_ok=True)
                    if not dest.exists() or inspect(dest)[2] != inspect(old)[2]:
                        shutil.copyfile(old, dest)
                    before = dest.relative_to(root).as_posix()
            record = {"image": relative.as_posix(), "language": language, "width": width, "height": height,
                      "sha256": digest, "revision": revision if dirname == "screens" else None,
                      "capture_origin": "final campaign capture" if dirname == "screens" else "development capture during Directive 4",
                      "state": state, "before": before}
            records.append(record)
            label = html.escape(relative.as_posix())
            href = quote(relative.as_posix())
            links = f'<a href="{href}">Открыть</a>'
            if before:
                links += f' · <a href="{quote(before)}">То же состояние до изменений</a>'
            figures.append(f'<figure data-locale="{language or ""}" data-size="{width}x{height}"><a href="{href}">'
                           f'<img loading="lazy" src="{href}" width="{width}" height="{height}" alt="{label}"></a>'
                           f'<figcaption>{label}<br>{width} × {height} · {links}</figcaption></figure>')
        sections.append(f'<section><h2>{title}</h2><div class="grid">{"".join(figures)}</div></section>')
    if not records:
        raise ValueError("No native review captures found")
    (root / "screens.json").write_text(json.dumps(records, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    page = """<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
<title>TERRACE — экраны внутренней сборки</title><style>
*{box-sizing:border-box}body{margin:0 auto;padding:24px;max-width:1700px;background:#1a1b19;color:#ede9de;font:16px system-ui}
h1,h2{font-family:Georgia,serif}nav{display:flex;gap:12px;flex-wrap:wrap}select{font:inherit}a{color:#e1c98d}
.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(100%,340px),1fr));gap:18px}
figure{margin:0;background:#252723;padding:8px}img{width:100%;height:auto}figcaption{overflow-wrap:anywhere;font-size:13px}
</style><h1>TERRACE · экраны внутренней сборки</h1><p>Кампания снята на итоговой игровой ревизии. Досье и особые состояния сняты во время разработки. Часть кадров штаба использует частный набор иллюстраций. В экспортированной игре используется собственная иллюстрация. Ссылка сравнения ведёт на прежний снимок с совпадающими игровыми параметрами.</p>
<nav><label>Язык <select id="lang"><option value="">Все</option><option>ru</option><option>en</option></select></label>
<label>Размер <select id="size"><option value="">Все</option><option>1280x720</option><option>1920x1080</option><option>2560x1440</option></select></label></nav>"""
    page += "".join(sections)
    page += """<script>const lang=document.querySelector('#lang'),size=document.querySelector('#size');
function filter(){for(const f of document.querySelectorAll('figure'))f.hidden=!!((lang.value&&f.dataset.locale!==lang.value)||(size.value&&f.dataset.size!==size.value));}
lang.onchange=size.onchange=filter;</script></html>"""
    (root / "index.html").write_text(page, encoding="utf-8")
    print(f"{len(records)} screenshots, {sum(bool(r['before']) for r in records)} state-matched comparisons")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("revision")
    args = parser.parse_args()
    generate(args.root.resolve(), args.baseline.resolve(), args.revision)
