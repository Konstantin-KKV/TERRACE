#!/usr/bin/env python3
"""Verify the entry counts, formats, CRCs and SHA-256 digests in a Production Kit."""

import argparse
from collections import Counter
import hashlib
from io import BytesIO
import json
from pathlib import Path, PurePosixPath
import sys
import zipfile

from audit_production_kit import checked_entries


def receipt(source):
    with source.open("rb") as stream:
        kit_sha256 = hashlib.file_digest(stream, "sha256").hexdigest()
    reports = []
    with zipfile.ZipFile(source) as outer:
        checked_entries(outer)
        manifest = json.loads(outer.read("ASSET_MANIFEST.json"))
        for declared in manifest["libraries"]:
            blob = outer.read(declared["path"])
            measured = hashlib.sha256(blob).hexdigest()
            with zipfile.ZipFile(BytesIO(blob)) as nested:
                files = checked_entries(nested)
                entries = len(nested.infolist())
                counts = Counter(PurePosixPath(name).suffix.lower() for name in files)
                bad_crc = nested.testzip()
            reports.append({
                "path": declared["path"],
                "sha256": measured,
                "expected_sha256": declared["sha256"],
                "archive_entries": entries,
                "expected_entries": declared["entries"],
                "file_entries": len(files),
                "formats": dict(sorted(counts.items())),
                "bad_crc": bad_crc,
                "ok": measured == declared["sha256"] and entries == declared["entries"] and bad_crc is None,
            })
        bad_crc = outer.testzip()
    return {"kit": source.name, "kit_sha256": kit_sha256, "outer_bad_crc": bad_crc, "archives": reports,
            "ok": bad_crc is None and bool(reports) and all(report["ok"] for report in reports)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kit", type=Path)
    args = parser.parse_args()
    result = receipt(args.kit)
    print(json.dumps(result, indent=2))
    return 0 if result["ok"] else 1


if __name__ == "__main__":
    sys.exit(main())
