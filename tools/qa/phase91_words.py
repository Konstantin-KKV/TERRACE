"""Reconcile native route captures and visible UI strings, offline, using generated slots only."""
import argparse
import contextlib
import csv
import io
import json
from pathlib import Path
import re

import phase9_routes as routes

SIZES = ("1280x720", "1920x1080", "2560x1440")
MODES = ("fresh", "old", "personal")
LANGS = ("ru", "en")
# These are the only intentional exceptions in these three controlled pilot slots.
# International fixtures and custom names must never be passed through a global ban.
LATIN = re.compile(r"[A-Za-z]{3,}")
CYRILLIC = re.compile(r"[А-Яа-яЁё]")
OK = {"PNG", "TERRACE", "Esc"}


def review(directory, pages, lang):
    files = sorted(directory.glob("*-words.json"))
    routes.expect(len(files) == len(pages), f"Missing page text in {directory}")
    rows = []
    for index, (file, page) in enumerate(zip(files, pages), 1):
        data = json.loads(file.read_text(encoding="utf-8"))
        routes.expect(file.name == f"{index:02}-words.json" and data["page"] == page and data["entries"],
                      f"Wrong page in {file}")
        total = 0
        exceptions = 0
        suspicious = 0
        for node, line, path in data["entries"]:
            routes.expect(node and path.endswith("/" + node) and line.strip(), str(file))
            total += 1
            if lang == "ru":
                words = LATIN.findall(line)
                exceptions += sum(word in OK for word in words)
                suspect = any(word not in OK for word in words)
            else:
                suspect = CYRILLIC.search(line) is not None
            if suspect:
                suspicious += 1
                print(directory.name, page, node, repr(line[:128]))
        rows.append((page, total, exceptions, suspicious))
    return rows


def verify(before, after):
    result = []
    for mode in MODES:
        baseline = before / (mode + "-control")
        control = after / (mode + "-control")
        with contextlib.redirect_stdout(io.StringIO()):
            target = routes.read(baseline)
            routes.expect(target == routes.read(control), mode + " changed without browsing")
        for size in SIZES:
            def pages(base, lang):
                return base / f"{mode}-{lang}-{size}"
            with contextlib.redirect_stdout(io.StringIO()):
                routes.compare(baseline, pages(before, "ru"), pages(before, "en"))
                routes.compare(control, pages(after, "ru"), pages(after, "en"))
                audit = []
                for lang in LANGS:
                    current = pages(after, lang)
                    state, language, route = routes.read(current)
                    previous = routes.read(pages(before, lang))
                    routes.expect(previous == (state, language, route), f"Changed route or state {current}")
                    routes.expect(f"({size.replace('x', ', ')})" in
                                  next(line for line in (current / "run.log").read_text().splitlines()
                                       if line.startswith("P9 OPEN ")), str(current))
                    audit.append((current, route, lang))
            for current, route, lang in audit:
                for row in review(current, route, lang):
                    result.append((mode, size, lang, *row, *target[0][-1][::2]))
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("before", "after", "csv"):
        parser.add_argument(key, type=Path)
    args = parser.parse_args()
    output = verify(args.before, args.after)
    with args.csv.open("x", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(("slot", "size", "lang", "page", "rows", "allowed_words", "review_rows",
                         "date_after", "sha256_after"))
        writer.writerows(output)
    print("MATCH", len(output), "pages", sum(r[4] for r in output), "rows",
          sum(r[5] for r in output), "allowed words", sum(r[6] for r in output), "review rows")
