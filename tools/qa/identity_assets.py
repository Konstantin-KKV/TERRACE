"""Cross-check development art, with optional byte checks on an installed library.

The output has no player data or machine paths. The source registers remain
authoritative. No local media or credit decisions are copied into an export.
"""
import csv
import hashlib
import io
import json
from pathlib import Path, PurePosixPath

import stage_founder_portraits as books


ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "docs/production/PHASE_6_ASSETS.csv"
BASE_REV = "6b0994a8f94d8d0b68863f19d368598f072e85ea1dcc272785c9d99bafc45ee9"
FOUNDER_REV = "93b0cc88ff471b29dd741d67b7c4afa11b0202753741f39d418daf06b5fea1b4"


def verified_text(path, expected):
    text = path.read_text(encoding="utf-8-sig")
    if hashlib.sha256(text.encode()).hexdigest() != expected:
        raise ValueError(f"Review changed art register {path.name}")
    return text


def library_entries():
    for row in csv.DictReader(io.StringIO(verified_text(BASE, BASE_REV))):
        if (row["Release"] != "False" or row["Eligibility"] != "development-only" or
                row["CommercialClearance"] != "pending" or not row["Source"] or not row["Attribution"]):
            raise ValueError("Missing or changed development scope for " + row["Path"])
        name = row["Path"]
        category = row["Category"].replace("\\", "/")
        purpose = category
        if category in ("stadium", "portraits"):
            source = ROOT / name
            if (source.parent != ROOT/"assets/illustrations" or source.is_symlink() or
                    hashlib.sha256(source.read_bytes()).hexdigest().upper() != row["Identifier"]):
                raise ValueError("Unregistered contact sheet " + name)
            name = category + "/" + source.name
            purpose = "standing end" if category == "stadium" else "member contact sheet"
        elif category == "interface-v2":
            purpose = "interface and map marks"
        elif category == "1.0":
            purpose = "pilot reference library"
        yield (name, row["Identifier"], row["Source"], row["Path"], purpose,
               row["Attribution"], row["License"], "PHASE_6_ASSETS.csv")

    originals = json.loads(verified_text(books.INDEX, FOUNDER_REV))
    selections = (
        ("regional-founder-photos", originals),
        ("regional-circuit-portraits", books.circuit_plates()),
        ("regional-circuit-alternatives", books.portrait_options()),
        ("regional-berezina-portraits", books.berezina_plates()),
        ("regional-reading-room-portraits", books.reading_plates()),
        ("regional-neretva-portraits", books.neretva_plates()),
        ("regional-ibai-portraits", books.ibai_plates()),
        ("regional-founding-chairs", books.founding_chairs()),
    )
    assigned = set()
    for book, pictures in selections:
        for record in pictures:
            number = record["Number"]
            code = record.get("Artwork", f"global_{number:03d}")
            if (record["ReleaseAllowed"] is not False or record["Sha256"] in assigned
                    or not code or not (record.get("Founder") or book == "regional-circuit-alternatives")):
                raise ValueError(f"Check rights, assignment and source cell in {book}, plate {number}")
            assigned.add(record["Sha256"])
            name = ("founders/" + code if pictures is originals else f"circuit/P-{number:03d}") + ".png"
            usage = "fictional founder " + record["Founder"] if "Founder" in record else "optional private portrait"
            yield ("portraits/" + name, record["Sha256"], books.LIBRARY, code, usage,
                   "individual credit unverified", "pending review", book + ".json")


def check_entries(entries, library=None):
    seen = set()
    for name, digest, source, key, usage, credit, rights, register in entries:
        path = PurePosixPath(name)
        if (path.is_absolute() or ".." in path.parts or "\\" in name or ":" in name or
                name.casefold() in seen or name != str(path) or not all((source,key,usage,credit,rights,register)) or
                len(digest) != 64 or set(digest) - set("0123456789ABCDEF")):
            raise ValueError("Invalid or duplicate art reference " + name)
        seen.add(name.casefold())
        if library is None:
            continue
        file = library / path
        if (not file.is_file() or file.resolve() != file.absolute() or
                hashlib.sha256(file.read_bytes()).hexdigest().upper() != digest):
            raise ValueError("Wrong or missing internal illustration or library file " + name)
    if library is not None:
        for folder in ("portraits", "stadium", "interface-v2", "1.0", "phase5"):
            for extra in (library / folder).rglob("*"):
                if extra.is_file() and extra.suffix.lower() in {".png",".jpg",".jpeg",".webp",".svg"}:
                    name = extra.relative_to(library).as_posix()
                    if name.casefold() not in seen:
                        raise ValueError("Unregistered internal image " + name)


def review(library=None, output=None):
    entries = list(library_entries())
    check_entries(entries, library.resolve(strict=True) if library is not None else None)
    if len(entries) != 688:
        raise ValueError("Review the number of development illustration and reference records.")
    if output is not None:
        with output.open("x", encoding="utf-8", newline="") as stream:
            csv_out = csv.writer(stream)
            csv_out.writerow(["library_path","edition_sha256","source","source_record","use","credit",
                              "rights","register","scope","commercial_clearance","release","installed_checked"])
            for entry in entries:
                csv_out.writerow([*entry, "development-only", "pending", False, library is not None])
    return len(entries)
