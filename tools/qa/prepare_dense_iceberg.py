"""Add public same-club peers to a new QA slot for the late-career keyboard route."""
import argparse
import gzip
import json
from pathlib import Path
import uuid


def prepare(source, destination, known=24):
    if not 1 <= known <= 10000:
        raise ValueError("Expected 1 to 10000 synthetic contacts.")
    with source.open("rb") as stream:
        compressed = stream.read(2) == b"\x1f\x8b"
        stream.seek(0)
        if compressed:
            with gzip.GzipFile(fileobj=stream) as reader:
                data = json.load(reader)
        else:
            data = json.load(stream)
    organizations = data["Organizations"]
    observer = next(group for group in organizations if group["Id"] == data["SelectedOrganizationId"])
    existing = {group["Id"] for group in organizations}
    other_club = next(club["Id"] for club in data["Clubs"] if club["Id"] != observer["ClubId"])
    width = max(2, len(str(known + 1)))
    for number in range(1, known + 2):
        identity = str(uuid.uuid5(uuid.NAMESPACE_URL, f"terrace/dense-iceberg/{number}"))
        if identity in existing:
            raise ValueError("This slot already contains the QA cohort.")
        organizations.append({
            "Id": identity, "Name": f"Archive terrace {number:0{width}d}",
            "ClubId": observer["ClubId"] if number <= known else other_club,
            "Cash": 0, "Governance": observer["Governance"], "Members": {}, "Principles": [],
        })
    # Write exclusively, preserving any existing input or output slot.
    with destination.open("xb") as stream:
        with gzip.GzipFile(fileobj=stream, mode="wb", mtime=0) as writer:
            writer.write(json.dumps(data, separators=(",", ":"), ensure_ascii=False).encode("utf-8"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--known", type=int, default=24)
    args = parser.parse_args()
    prepare(args.source, args.destination, args.known)
