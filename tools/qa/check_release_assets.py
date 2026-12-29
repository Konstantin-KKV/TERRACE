#!/usr/bin/env python3
"""Fail packaging when unreviewed content appears under the Godot source project."""

import argparse
import hashlib
import json
import os
import re
from datetime import date
from pathlib import Path
import sys


def private_workspace_file(relative: str) -> bool:
    # The player profile, private imports and editor output stay local even
    # if their paths and digests were accidentally added to the art manifest.
    *parents, name = relative.casefold().replace("\\", "/").split("/")
    return bool({"practice-v1", "workshop-v1", "workshop-import", "goods-drafts", "goods-import",
                 "goods-templates", "worlds"}.intersection(parents) or
                name in {"archive-tabs.cfg", "interface.cfg", "presentation.cfg",
                         "hq-walk-v1.cfg", "circuit-portraits-v1.cfg"} or
                re.fullmatch(r"\.terrace-save-[0-9a-f]{32}\.tmp", name) or
                re.fullmatch(r"(?:local|league-\d+)-[0-9a-f]{12}\.json", name) or
                name.endswith((".terrace-goods.json", ".terrace-proof.png")) or
                re.fullmatch(r"(?:campaign-save(?:-\d+)?|first-banner-v1)\.json(?:\..*)?", name))


def runtime_register(manifest: Path, distribution: bool = False) -> list[str]:
    """Cross-check the packaging decision with the human-facing source register."""
    errors = []
    try:
        allow = json.loads(manifest.read_text(encoding="utf-8"))
        master = json.loads(manifest.with_name("ASSET_MANIFEST.json").read_text(encoding="utf-8"))
    except (OSError, ValueError) as error:
        return [f"Runtime register unavailable: {error}"]
    if (not isinstance(allow, dict) or not isinstance(master, dict)
            or master.get("schema_version") != 2 or master.get("runtime_allowlist") != manifest.name
            or allow.get("default_release_allowed") is not False
            or master.get("release_allowed_by_default") is not False
            or not isinstance(master.get("pending_production_kit"), dict)
            or master["pending_production_kit"].get("release_allowed") is not False):
        return ["Invalid runtime registry or unsafe default"]

    def index(rows, field):
        result = {}
        if not isinstance(rows, list) or not rows:
            errors.append(f"Missing inventory: {field}")
            return result
        folded = set()
        for item in rows:
            path = item.get(field) if isinstance(item, dict) else None
            if (not isinstance(path, str) or not path or "\\" in path or ":" in path
                    or any(part in {"", ".", ".."} for part in path.split("/"))):
                errors.append(f"Invalid asset path in {field}")
                continue
            if path.casefold() in folded:
                errors.append(f"Duplicate asset path: {path}")
            folded.add(path.casefold())
            result[path] = item
        return result

    targets = index(allow.get("files"), "path")
    records = index(master.get("approved_files"), "runtime_path")
    for path in sorted(records.keys() ^ targets.keys()):
        errors.append(f"Unpaired runtime record: {path}")
    for path in sorted(records.keys() & targets.keys()):
        decision, source = targets[path], records[path]
        digest = source.get("sha256")
        if (source.get("id") != "runtime:" + path or not isinstance(digest, str)
                or not re.fullmatch("[0-9a-f]{64}", digest) or decision.get("sha256") != digest
                or decision.get("provenance") != source.get("provenance")
                or not all(isinstance(source.get(k), str) and source[k].strip()
                           for k in ("credit", "provenance", "review_source"))):
            errors.append(f"Missing or inconsistent source: {path}")
            continue
        evidence = source["review_source"]
        if path.startswith("fonts/"):
            note = records.get(evidence, {})
            if (not evidence.startswith("fonts/") or not evidence.endswith("-OFL.txt")
                    or note.get("credit") != source["credit"] or note.get("review_source") != evidence
                    or note.get("review") != "approved_for_release"):
                errors.append(f"Missing or mismatched font notice: {path}")
        else:
            if path.endswith(".tscn"):
                expected = "src/Terrace.Client/" + path
            elif path == "art/world-land.svg":
                expected = "tools/generate_directory_outline.py"
            else:
                expected = "docs/assets/LEGAL_REVIEW_STATUS.md"
            if evidence != expected or not (Path(__file__).resolve().parents[2] / expected).is_file():
                errors.append(f"Missing review reference: {path}")
        private = evidence == "docs/assets/LEGAL_REVIEW_STATUS.md"
        if private:
            if (source.get("review") != "approved_for_development" or decision.get("review") != "internal_only"
                    or decision.get("release_allowed") is not False):
                errors.append(f"Internal artwork cannot self-clear: {path}")
            if distribution:
                errors.append(f"Distribution blocked for internal artwork: {path}")
        elif (source.get("review") != "approved_for_release" or decision.get("review") != "approved"
              or decision.get("release_allowed") is not True):
            errors.append(f"Mismatched approval: {path}")
    return sorted(errors)


def check(project: Path, manifest: Path, qa_script: Path | None = None) -> list[str]:
    catalog = json.loads(manifest.read_text(encoding="utf-8"))
    approved = {
        record["path"]: record["sha256"]
        for record in catalog["files"]
        if (record.get("release_allowed") is True and record.get("review") == "approved")
        or (record.get("release_allowed") is False and record.get("review") == "internal_only")
    }
    errors = []
    actual = set()
    for folder, directories, filenames in os.walk(project, followlinks=False):
        root = Path(folder)
        for directory in directories[:]:
            if (root / directory).is_symlink():
                errors.append(f"Linked directory: {(root / directory).relative_to(project).as_posix()}")
                directories.remove(directory)
            elif root == project and directory in {".godot", ".mono", "bin", "obj"}:
                directories.remove(directory)
        for filename in filenames:
            entry = root / filename
            relative = entry.relative_to(project).as_posix()
            if entry.is_symlink() or not entry.is_file():
                errors.append(f"Non-regular file: {relative}")
                continue
            if private_workspace_file(relative):
                errors.append(f"Private campaign content cannot be exported: {relative}. "
                              "Permission to play locally grants no distribution rights.")
                actual.add(relative)
                continue
            if relative in approved:
                actual.add(relative)
                with entry.open("rb") as stream:
                    digest = hashlib.file_digest(stream, "sha256").hexdigest()
                if digest != approved[relative]:
                    errors.append(f"Hash mismatch: {relative}")
                continue
            if qa_script is not None and root == project:
                if filename == qa_script.name:
                    if entry.read_bytes() != qa_script.read_bytes():
                        errors.append(f"Packaged QA script differs from the checked source: {relative}")
                    continue
                if filename == qa_script.name + ".uid" and entry.with_suffix("").is_file():
                    if not re.fullmatch(rb"uid://[a-z0-9]{1,24}\r?\n?", entry.read_bytes()):
                        errors.append(f"Invalid Godot script UID: {relative}")
                    continue
            if filename.endswith(".import") and relative.removesuffix(".import") in approved:
                continue
            if root == project and (
                filename.endswith(".cs")
                or (filename.endswith(".cs.uid") and entry.with_suffix("").is_file())
                or filename in {"project.godot", "export_presets.cfg", "Terrace.Client.csproj", "Terrace.Client.sln"}
            ):
                continue
            errors.append(f"Not approved for export: {relative}")
    errors.extend(f"Missing approved file: {item}" for item in sorted(approved.keys() - actual))
    return sorted(errors)


def symbol_register(project: Path, core: Path, distribution: bool = False) -> list[str]:
    """The plate data and the Godot renderer are source code, outside the image manifest."""
    register = core / "Content" / "symbol-review-v1.json"
    files = {"SymbolRegistry.cs": core / "SymbolRegistry.cs", "MainScene.Symbols.cs": project / "MainScene.Symbols.cs"}
    if any(p.is_symlink() or not p.is_file() for p in (register, *files.values())):
        return ["Missing or linked symbol register, plates or renderer."]
    errors = []
    try:
        index = json.loads(register.read_text(encoding="utf-8"))
        # Normalize checkout line endings, retaining every other byte.
        digests = {name: hashlib.sha256(p.read_bytes().replace(b"\r\n", b"\n")).hexdigest()
                   for name, p in files.items()}
        if index["Revision"] != 1 or index["SourceDigests"] != digests:
            errors.append("Symbol plates or renderer changed since the internal inventory.")
        declarations = re.findall(r'Plate\("([a-z0-9-]+)",SymbolKind\.(\w+)', files["SymbolRegistry.cs"].read_text(encoding="utf-8"))
        expected = {"symbol/" + key: kind for key, kind in declarations}
        rows = index["Plates"]
        if not expected or len(expected) != len(declarations) or len(rows) != len(expected) or {
            row["Id"]: row["Kind"] for row in rows
        } != expected:
            errors.append("Unregistered, missing or repeated symbol.")
        references = {
            "symbol/by-state-2026": ("CountryReference", "docs/research/PHASE_8_BELARUS.md"),
            "symbol/by-heritage-01": ("HistoricalReference", "docs/research/PHASE_8_BELARUS.md"),
            "symbol/es-state-2026": ("CountryReference", "docs/research/PHASE_8_IBAI.md"),
            "symbol/es-senyera": ("RegionalReference", "docs/research/PHASE_8_IBAI.md"),
            "symbol/es-ikurrina": ("RegionalReference", "docs/research/PHASE_8_IBAI.md"),
        }
        for row in rows:
            key = row["Id"]
            basis, source = references.get(key, ("OriginalArt", "src/Terrace.Core/SymbolRegistry.cs"))
            if (row["Basis"] != basis or row["Source"] != source
                    or date.fromisoformat(row["SourceChecked"]) > date.fromisoformat(row["Recorded"])
                    or row["CreativeRights"] != "Pending" or row["Scope"] != "Internal"
                    or row["Distribution"] != "Hold"):
                errors.append(f"Invalid source or unsupported review state for {key}")
            if distribution:
                errors.append(f"Distribution blocked for {key}. No rights evidence in the internal register.")
    except (KeyError, ValueError, TypeError, OSError) as exc:
        errors.append(f"Invalid symbol register ({type(exc).__name__}).")
    return errors


def chant_register(project: Path, core: Path, distribution: bool = False) -> list[str]:
    """Only the registered in-project mixer may supply the two studio previews."""
    source = project / "PresentationAudio.Stand.cs"
    register = core / "Content" / "chant-library-v1.json"
    pattern = project / "MainScene.Chants.cs"
    if any(p.is_symlink() or not p.is_file() for p in (source, register, pattern)):
        return ["Missing or linked chant source or library."]
    try:
        index = json.loads(register.read_text(encoding="utf-8"))
        digest = hashlib.sha256(source.read_bytes().replace(b"\r\n", b"\n")).hexdigest()
        text = pattern.read_text(encoding="utf-8")
        start = text.index("internal static double[] ChantAccents(")
        pattern_hash = hashlib.sha256(text[start:text.index(";", start)+1].encode("utf-8")).hexdigest()
        if index["Revision"] != 1 or index["Mixer"] != digest or index["Pattern"] != pattern_hash:
            return ["Stand mixer changed since the chant inventory."]
        parts = {"north-bank-pulse": "Unison", "two-ends-echo": "Answer"}
        rows = index["Cues"]
        if len(rows) != len(parts) or {cue["Id"]: cue["Parts"] for cue in rows} != parts:
            return ["Missing, duplicate or unrecognized chant."]
        for cue in rows:
            if (cue["Edition"] != 1 or cue["Source"] != "Procedural" or cue["Author"] != "TERRACE"
                    or cue["Language"] != "zxx" or cue["Access"] != "Internal"
                    or cue["Commercial"] != "PendingReview" or cue["Uses"] != ["Studio", "Stand", "Replay"]
                    or cue["Evidence"] != "docs/production/PHASE_73_AUDIO_REPORT.md"):
                return ["Unreviewed source, credit, rights change or additional chant use."]
        if distribution:
            return [f"Distribution blocked for {key}. Chant review pending." for key in parts]
        return []
    except (KeyError, ValueError, TypeError, OSError):
        return ["Invalid chant register."]


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--qa-script", type=Path, help="Admit one packaged QA script by matching its source bytes.")
    parser.add_argument("--distribution", action="store_true", help="Also require evidence for distribution beyond internal QA.")
    parser.add_argument("--identity-report", type=Path, help="Write a new private art inventory outside the project export.")
    parser.add_argument("--check-library", type=Path, help="Verify actual illustrations in a full local development library.")
    args = parser.parse_args()
    if args.identity_report and (args.project.resolve() in args.identity_report.resolve().parents or
                                 args.identity_report.resolve() == args.project.resolve()):
        parser.error("Keep the private report outside the export.")
    if not args.project.is_dir():
        parser.error("project must be a directory")
    errors = runtime_register(args.manifest, args.distribution)
    if any(not error.startswith("Distribution blocked for internal artwork: ") for error in errors):
        for error in errors:
            print(error, file=sys.stderr)
        return 1
    errors.extend(check(args.project, args.manifest, args.qa_script))
    core = Path(__file__).resolve().parents[2] / "src" / "Terrace.Core"
    errors.extend(symbol_register(args.project, core, args.distribution))
    errors.extend(chant_register(args.project, core, args.distribution))
    import identity_assets
    try:
        count = identity_assets.review(args.check_library, args.identity_report)
    except (ValueError, KeyError, TypeError, OSError) as exc:
        errors.append(f"Internal art register failed: {exc}")
    else:
        checked = "checked on disk" if args.check_library else "registers only"
        print(f"INTERNAL ART {count} records, {checked}, distribution on hold")
    for error in errors:
        print(error, file=sys.stderr)
    if errors:
        return 1
    print("GODOT EXPORT ASSET ALLOWLIST PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
