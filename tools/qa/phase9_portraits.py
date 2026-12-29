"""Reconcile local registers with the signed-off internal selection and supplier metadata."""
from collections import Counter
import argparse
import csv
import hashlib
import io
import json
from pathlib import Path
import struct
from zipfile import ZipFile

import stage_founder_portraits as books
import identity_assets
from phase9_ledger import require


def plates(kit, library):
    with ZipFile(kit) as source:
        entry = source.getinfo(books.LIBRARY)
        require(entry.file_size == 151922351, "Unexpected edition")
        blob = source.read(entry)
    require(hashlib.sha256(blob).hexdigest() == books.DIGEST, "Portrait library mismatch")
    used, cells = set(), set()
    with ZipFile(io.BytesIO(blob)) as archive:
        records = json.loads(archive.read("portrait_registry.json"))["portraits"]
        by_id = {r["id"]:r for r in records}
        require(len(records) == len(by_id), "Duplicate portrait key")
        for path, digest, origin, code, purpose, credit, rights, book in identity_assets.library_entries():
            if origin != books.LIBRARY:
                continue
            row = by_id[code]
            # Earlier global originals carry no sheet/cell fields. Keep their direct file
            # identity and explicitly record missing coordinates instead of guessing them.
            if "source_cell" in row:
                cell = (row["source"], *row["source_cell"])
                require(len(cell) == 3, "Missing source coordinates")
            else:
                require(row["collection"] == "global" and "source" not in row, "Unmapped cell")
                cell = (row["path"], "", "")
            require(cell not in cells and digest not in used, "Reused source cell or illustration")
            cells.add(cell)
            used.add(digest)
            require(row["fictional"] is True and row["allowed_regions"] == ["*"], "Review assignment scope")
            data = archive.read(row["path"])
            require(hashlib.sha256(data).hexdigest().upper() == digest, "Supplier hash differs")
            installed = library/path
            require(not installed.is_symlink() and installed.read_bytes() == data, "Local edition differs")
            require(data.startswith(b"\x89PNG\r\n\x1a\n") and struct.unpack(">II", data[16:24]) ==
                    (row["width"], row["height"]) == (256, 256), "Unexpected dimensions")
            yield [Path(path).stem, purpose, book, origin, code, *cell, digest, "256x256", "full square",
                   "monochrome register", "all regions", row.get("age_range", "unspecified"),
                   row.get("presentation", "unspecified"), row.get("review_status", "unspecified"),
                   credit, rights, "internal only"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kit", type=Path)
    parser.add_argument("library", type=Path)
    parser.add_argument("report", type=Path)
    args = parser.parse_args()
    rows = list(plates(args.kit, args.library))
    require(rows and len({r[0] for r in rows}) == len(rows), "Incomplete or repeated register")
    with args.report.open("x", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow("id assignment register library source_id sheet row column sha256 pixels crop "
                        "display eligibility declared_age declared_presentation review credit rights scope".split())
        writer.writerows(rows)
    print("Prints", len(rows), "unique source references and digests")
    print(Counter(r[2] for r in rows))
    print("Declared age and presentation", Counter((str(r[13]), str(r[14])) for r in rows))


if __name__ == "__main__":
    main()
