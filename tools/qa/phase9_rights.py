"""Cross-register private and packaged TERRACE sources without making clearance decisions."""
import argparse
from collections import Counter, defaultdict
import csv
import hashlib
import json
from pathlib import Path
import re
import zipfile

from audit_interface_kits import audit as inspect_interface, check_design, check_expansion
from audit_production_kit import audit as inspect_production, checked_entries
import check_release_assets as release
import identity_assets as art
from phase9_macos import ROOT, PROJECT, REGISTER, DATA, digest, inventory, require, validate_pack
from stage_terrace_art import KIT_HASHES

CORE = ROOT / "src/Terrace.Core"
KIT = {"production": "TERRACE_Production_Kit_1.0.zip", "design": "TERRACE_Design_Kit_2.0.zip",
       "expansion": "TERRACE_Expansion_Kit_3.0.zip", "legacy": "TERRACE_PHASE_5_PRODUCTION_HANDOFF.zip",
       "prototype": "TERRACE_Workshop_Prototype.zip"}
PINS = {**KIT_HASHES, "prototype": "d0f1e9f10fcec62b7cede7f1652555e85fedf02d61d2c5fc8b270ff04d33d0bd",
        "legacy": "625a4553ee2a4ebd3a0c3ac105ad0a440c3bde29784985035431f31c3fe8b7a8"}
UNKNOWN = "unknown"


def item(section, key, sha, original, copy, provider, changes, fallback, *,
         attribution=UNKNOWN, evidence=UNKNOWN, created=UNKNOWN, source_type=UNKNOWN,
         scope="private reference only", review="unknown", in_pack="", pack_sha=""):
    require(re.fullmatch("[0-9a-f]{64}", sha) and
            (not pack_sha or re.fullmatch("[0-9a-f]{64}", pack_sha)), "Bad asset hash " + key)
    row = dict(section=section, id=key, sha256=sha, original=original, copy=copy, provider=provider,
               origin=source_type, creation_date=created, license_evidence=evidence, credit=attribution,
               alterations=changes, scope=scope, register_decision=review, commercial_clearance="unresolved",
               distribution="hold", fallback=fallback, pack_path=in_pack or "not mapped",
               pack_sha256=pack_sha or "not mapped")
    for value in row.values():
        require(value and not value.lstrip().startswith(("=", "+", "-", "@", "/", "\\")) and
                not any(ch in value for ch in "\n\r\t") and "/Users/" not in value, "Unsafe field " + key)
    return row


def verify_body(body, payload, name):
    offset = body.find(payload)
    require(payload and offset >= 0 and body.find(payload, offset + 1) == -1, "Missing or ambiguous content " + name)
    return offset


def embedded(app, manifest):
    for assembly in ("Terrace.Application", "Terrace.Core", "Terrace.Simulation"):
        binaries = [DATA + arch + "/" + assembly + ".dll" for arch in ("arm64", "x86_64")]
        bodies = [(app / name).read_bytes() for name in binaries]
        for binary, body in zip(binaries, bodies):
            require(hashlib.sha256(body).hexdigest() == manifest[binary], "Changed assembly " + binary)
        for file in sorted((ROOT / "src" / assembly / "Content").rglob("*.json")):
            require(not file.is_symlink() and file.is_file(), "Unexpected data file")
            source = file.relative_to(ROOT).as_posix()
            raw = file.read_bytes()
            json.loads(raw)
            offsets = [verify_body(body, raw, source) for body in bodies]
            yield item("content", source, digest(file), source,
                       " | ".join(f"{binary} at {offset}" for binary, offset in zip(binaries, offsets)),
                       "TERRACE project data", "verbatim data in each assembly", "hold affected scenario",
                       source_type="fictional or referenced, per-record evidence required",
                       scope="included in internal app", in_pack="two assembly payloads", pack_sha=digest(file))


def packaged(evidence):
    app = evidence / "Clean install/TERRACE.app"
    report = json.loads((evidence / "verified.json").read_text())
    archive = evidence / report["archive"]
    require(archive.parent == evidence and not archive.is_symlink() and
            archive.name == "TERRACE-Internal-mac-" + report["revision"][:8] + ".zip" and
            digest(archive) == report["archive_sha256"] and report["distribution"] is False,
            "Unexpected internal export archive")
    manifest = json.loads((evidence / "app.json").read_text())
    require(inventory(app) == manifest and len(manifest) == report["app_files"], "Application inventory mismatch")
    with zipfile.ZipFile(archive) as kit:
        files = checked_entries(kit)
        require(files.keys() == {"TERRACE.app/" + name for name in manifest} and
                all(hashlib.sha256(kit.read(files["TERRACE.app/" + name])).hexdigest() == pin
                    for name, pin in manifest.items()), "Exported archive or membership changed")
    packed = json.loads((evidence / "pack.json").read_text())
    require(len(packed) == report["pack_count"], "Pack size changed")
    pack = validate_pack(packed)
    require(pack == json.loads((evidence / "source-assets.json").read_text()), "Source mapping changed")
    for row in json.loads(REGISTER.with_name("ASSET_MANIFEST.json").read_text())["approved_files"]:
        path = row["runtime_path"]
        status = pack[path]
        require(status["source_sha256"] == row["sha256"], "Source identity mismatch")
        src = "src/Terrace.Client/" + path
        review = row["review_source"]
        if path.startswith("fonts/"):
            kind, substitute, license_ref = "third-party font or notice", "built-in system text", "src/Terrace.Client/" + review
            require(review.endswith("-OFL.txt") and (PROJECT / review).is_file(), "Missing font notice")
        elif path.endswith(".svg"):
            kind, substitute, license_ref = "derived map", "directory list", "docs/research/ASSET_REGISTRY.csv#map-pilot-land"
        elif path.endswith(".jpg"):
            kind, substitute, license_ref = "generated, provider unknown", "text and initials", UNKNOWN
        else:
            kind, substitute, license_ref = "project scene", "hold build", UNKNOWN
        yield item("runtime", path, row["sha256"], src, status["packed"], row["provenance"],
                   "see " + review, substitute, evidence=license_ref, attribution=row["credit"],
                   source_type=kind, scope="included in internal pack", review=row["review"],
                   in_pack=status["packed"], pack_sha=status["packed_sha256"])
    yield from embedded(app, manifest)


def verified_archives(references):
    for kind, filename in KIT.items():
        path = references / filename
        require(not path.is_symlink() and path.is_file() and digest(path) == PINS[kind], "Kit changed " + kind)
        if kind == "production":
            report = inspect_production(path)
            require(len(report["files"]) == 2915 and len(report["libraries"]) == 10, "Incomplete kit")
            for row in report["files"]:
                require(row["release_allowed"] is False, "Reassess changed scope")
                yield kind, row["source"], row["sha256"]
        elif kind in ("design", "expansion"):
            report = inspect_interface(path, check_design if kind == "design" else check_expansion)
            for row in report["members"]:
                yield kind, row["path"], row["sha256"]
        else:
            with zipfile.ZipFile(path) as archive:
                for name, info in sorted(checked_entries(archive).items()):
                    yield kind, name, hashlib.sha256(archive.read(info)).hexdigest()


def font_pins():
    pins = re.findall(r'"([a-z-]+-(?:latin|cyrillic))" => "([0-9a-f]{64})",',
                      (PROJECT / "TerraceKitArt.cs").read_text())
    require(len(pins) == len(dict(pins)) == 6, "Unexpected workshop fonts")
    return dict(pins)


def workshop(library, by_hash):
    folder = library / "workshop-type"
    pins = font_pins()
    require(not folder.is_symlink() and {p.name for p in folder.iterdir()} == {f + ".woff" for f in pins},
            "Unexpected workshop font directory")
    for code, pin in pins.items():
        face = folder / (code + ".woff")
        require(not face.is_symlink() and face.is_file() and digest(face) == pin, "Changed private font " + code)
        origins = [name for kind, name in by_hash.get(pin, []) if kind == "prototype"
                   and Path(name).name.startswith(code + "-") and name.endswith(".woff")]
        require(len(origins) == 1, "Untraceable prototype file " + code)
        yield item("workshop", code, pin, KIT["prototype"] + "!/" + origins[0], "workshop-type/" + face.name,
                   "Fontsource per TerraceKitArt.cs", "verbatim", "packaged typeface", scope="development only",
                   source_type="third-party subset", attribution="provider attribution pending")


def local_items(references, library):
    origins = defaultdict(list)
    for kit, name, pin in verified_archives(references):
        origins[pin].append((kit, name))
        yield item("kit-" + kit, name, pin, KIT[kit] + "!/" + name, "original in private archive",
                   "supplied kit, upstream unverified", "unmodified member", "exclude from runtime")
    art.review(library)
    tracked = {"eligibility.csv"}
    for record in workshop(library, origins):
        tracked.add(record["copy"])
        yield record
    for name, pin, origin, key, usage, credit, rights, register in art.library_entries():
        pin = pin.lower()
        tracked.add(name)
        created = kind = UNKNOWN
        source = origin + "!/" + key
        if origin.startswith("ImageGen"):
            last = int(Path(key).stem.split("-v")[-1])
            early = 1 if "terrace-end" in key else 5
            created = "2026-12-14" if last <= early else "2026-12-15"
            source, kind = key, "AI generated"
        elif name in {"1.0/index.html", "1.0/selection.json", "interface-v2/index.json"}:
            kind = "local generated index"
        else:
            candidates = [(kit, member) for kit, member in origins[pin]
                          if (origin != KIT["legacy"] or kit == "legacy") and
                          (not origin.startswith("libraries/") or member.startswith(origin + "!/"))]
            require(candidates, "No original matching " + name)
            source = " | ".join(KIT[kit] + "!/" + member for kit, member in candidates)
            kind = "verbatim hash match, upstream unknown"
        suffix = Path(name).suffix.lower()
        fallback = ("procedural bed" if suffix == ".wav" else "initials" if name.startswith("portraits/")
                    else "built-in presentation")
        yield item("library", name, pin, source, name, origin, "same registered bytes, " + usage, fallback,
                   created=created, source_type=kind, attribution=credit, review=register + " / " + rights,
                   scope="development only")
    for f in library.rglob("*"):
        require(not f.is_symlink() and (f.is_dir() or f.relative_to(library).as_posix() in tracked),
                "Unregistered development file")
    require((library / "eligibility.csv").is_file(), "Missing local eligibility index")
    with (library / "eligibility.csv").open(encoding="utf-8-sig") as file:
        entries = list(csv.DictReader(file))
    require(len(entries) == len({row["Path"].casefold() for row in entries}) == 167, "Eligibility count drift")
    for record in entries:
        name = record["Path"]
        require(name in tracked and record["Release"] == "False" and record["Eligibility"] == "development-only" and
                digest(library / name) == record["SHA256"].lower(), "Check eligibility " + name)


def authored():
    for path in sorted((ROOT / "docs/design/concepts").glob("*.png")):
        name = path.relative_to(ROOT).as_posix()
        yield item("concept", name, digest(path), name, "no runtime copy", UNKNOWN, UNKNOWN, "exclude")
    with (ROOT / "docs/research/ASSET_REGISTRY.csv").open() as stream:
        for record in csv.DictReader(stream):
            if record["category"] == "geography":
                yield item("atlas", record["asset_id"], digest(ROOT / record["path"]), record["source_url"],
                           record["path"], record["author"], "projected pilot data", "directory list",
                           source_type="third-party source", evidence="docs/research/ASSET_REGISTRY.csv",
                           attribution=record["attribution"], review=record["license"] + " " + record["license_version"])
    ground_path = "src/Terrace.Application/Content/verified-ground-sources.json"
    for ground in json.loads((ROOT / ground_path).read_text()):
        yield item("ground", ground["ClubId"], digest(ROOT / ground_path), ground["Source"], ground_path,
                   "source recorded for this venue", "coordinate record in shared JSON", "no marker",
                   source_type="third-party source", scope="internal data")
    symbols = json.loads((CORE / "Content/symbol-review-v1.json").read_text())
    for plate in symbols["Plates"]:
        yield item("symbol", plate["Id"], symbols["SourceDigests"]["SymbolRegistry.cs"],
                   "src/Terrace.Core/SymbolRegistry.cs with " + plate["Source"],
                   "src/Terrace.Client/MainScene.Symbols.cs", "TERRACE drawing", "rendered at runtime",
                   "hide image and retain context", source_type=plate["Basis"], review=plate["CreativeRights"],
                   scope=plate["Scope"])
    sound = json.loads((CORE / "Content/chant-library-v1.json").read_text())
    for cue in sound["Cues"]:
        yield item("cue", cue["Id"], sound["Mixer"], "src/Terrace.Core/Content/chant-library-v1.json",
                   "src/Terrace.Client/PresentationAudio.cs", cue["Author"], "generated in play", "mute",
                   attribution=cue["Author"], source_type=cue["Source"], scope=cue["Access"], review=cue["Commercial"])
    for filename in ("PresentationAudio.cs", "PresentationAudio.Stand.cs"):
        rel = "src/Terrace.Client/" + filename
        yield item("audio generator", filename, digest(ROOT / rel), rel, "compiled client",
                   "TERRACE", "runtime synthesis or mix", "mute", source_type="project source",
                   scope="internal runtime")


def check_records(rows):
    ids = set()
    for row in rows:
        key = (row["section"], row["id"].casefold())
        require(key not in ids and row["commercial_clearance"] == "unresolved" and
                row["distribution"] == "hold", "Duplicate or changed scope " + row["id"])
        ids.add(key)
    return dict(sorted(Counter(r["section"] for r in rows).items()))


def gather(references, library, evidence):
    for distribution in (False, True):
        errors = (release.runtime_register(REGISTER, distribution) +
                  release.symbol_register(PROJECT, CORE, distribution) +
                  release.chant_register(PROJECT, CORE, distribution))
        require(len(errors) == (24 if distribution else 0) and
                all(x.startswith("Distribution blocked") for x in errors), "Review runtime or hold list")
    require(not release.check(PROJECT, REGISTER), "Invalid export tree")
    rows = [*packaged(evidence), *authored(), *local_items(references, library)]
    counts = check_records(rows)
    require(counts.get("content") == 98 and counts.get("runtime") == 14 and counts.get("library") == 688,
            "Review counts before accepting inventory")
    return rows, counts


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    for key in ("references", "library", "evidence", "csv"):
        cli.add_argument(key, type=Path)
    args = cli.parse_args()
    require(PROJECT not in args.csv.resolve().parents and args.csv.suffix == ".csv",
            "Keep private inventories out of the game")
    entries, summary = gather(args.references, args.library, args.evidence)
    with args.csv.open("x", encoding="utf-8-sig", newline="") as stream:
        table = csv.DictWriter(stream, fieldnames=entries[0], lineterminator="\n")
        table.writeheader()
        table.writerows(entries)
    print(summary)
    print("INVENTORY", len(entries), digest(args.csv), "all held")
