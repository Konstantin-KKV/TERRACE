"""Inspect the supplied portrait edition, installed allowlist and real founding register."""
import argparse
from collections import Counter
import csv
import hashlib
import io
import json
from pathlib import Path
import struct
from zipfile import ZipFile
import zlib

import phase9_portraits
from phase9_ledger import require
import stage_founder_portraits as books


def inspect_print(data):
    require(data[:8] == b"\x89PNG\r\n\x1a\n", "Not PNG")
    pos, compressed = 8, bytearray()
    while pos < len(data):
        size, tag = struct.unpack_from(">I4s", data, pos)
        end = pos+8+size
        require(zlib.crc32(data[pos+4:end]) == struct.unpack_from(">I", data, end)[0], "CRC")
        payload = data[pos+8:end]
        if pos == 8:
            require(tag == b"IHDR" and struct.unpack(">IIBBBBB", payload) == (256, 256, 8, 2, 0, 0, 0),
                    "Expected non-interlaced RGB8 256px portrait")
        require(tag != b"tRNS", "Unexpected transparent colour")
        if tag == b"IDAT":
            compressed.extend(payload)
        pos = end+4
        if tag == b"IEND":
            break
    require(tag == b"IEND" and pos == len(data), "Missing PNG trailer")
    image = zlib.decompress(compressed)
    require(len(image) == 256*769 and max(image[::769]) <= 4, "Invalid scanlines")


def inventory(kit, library, register, target):
    selected = {row[4]: row for row in phase9_portraits.plates(kit, library)}
    with ZipFile(kit) as source, ZipFile(io.BytesIO(source.read(books.LIBRARY))) as archive:
        meta = json.loads(archive.read("portrait_registry.json"))
        entries = meta["portraits"]
        digests = set()
        counts = Counter()
        require(len(entries) == meta["actual_count"], "Registry count")
        require(set(selected) <= {d["id"] for d in entries}, "Missing assignment")
        for record in entries:
            data = archive.read(record["path"])
            inspect_print(data)
            digests.add(hashlib.sha256(data).digest())
            counts[record["collection"]] += 1
        print("Edition", meta["version"], "entries", len(archive.namelist()), "target", meta["target_count"],
              "declared", len(entries), "unique file hashes", len(digests), "RGB8", counts)
        print("Installed allowlist", len(selected), Counter(row[2] for row in selected.values()))
    with register.open(newline="") as fp:
        rows = list(csv.DictReader(fp))
    require(len(rows) == 16 and len({r["circuit"] for r in rows}) == 16, "Country sample")
    with target.open("x", newline="") as stream:
        writer = csv.DictWriter(stream, list(rows[0]) + "edition source usage metadata fallback rights money fx".split(),
                                lineterminator="\n")
        writer.writeheader()
        for row in rows:
            require(int(row["verified_plates"])+int(row["initials"]) == int(row["founders"]), row["circuit"])
            writer.writerow(dict(row, edition=books.LIBRARY, source="Country_starts_keep_their_founding_register",
                                 usage="founders only, seed 99 and 2026, compressed reload",
                                 metadata="age and presentation unspecified", fallback="initials",
                                 rights="internal, commercial pending", money="abstract decimal unit",
                                 fx="no exchange operation or rate"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("kit", "library", "register", "target"):
        parser.add_argument(name, type=Path)
    inventory(**vars(parser.parse_args()))
