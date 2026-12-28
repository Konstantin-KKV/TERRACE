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
    # Matches WorkFolder, StudyFolder, the PNG drop folder and all three slots.
    # An asset review cannot turn a copied save or its backup into runtime art.
    *parents, name = relative.casefold().replace("\\", "/").split("/")
    return bool({"practice-v1", "workshop-v1", "workshop-import", "goods-drafts", "goods-import",
                 "goods-templates"}.intersection(parents) or
                name.endswith((".terrace-goods.json", ".terrace-proof.png")) or
                re.fullmatch(r"(?:campaign-save(?:-\d+)?|first-banner-v1)\.json(?:\..*)?", name))


def check(project: Path, manifest: Path, qa_script: Path | None = None) -> list[str]:
    catalog = json.loads(manifest.read_text(encoding="utf-8"))
    approved = {
        record["path"]: record["sha256"]
        for record in catalog["files"]
        if record.get("release_allowed") is True
        and record.get("review") == "approved"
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
    args = parser.parse_args()
    if not args.project.is_dir():
        parser.error("project must be a directory")
    errors = check(args.project, args.manifest, args.qa_script)
    core = Path(__file__).resolve().parents[2] / "src" / "Terrace.Core"
    errors.extend(symbol_register(args.project, core, args.distribution))
    errors.extend(chant_register(args.project, core, args.distribution))
    for error in errors:
        print(error, file=sys.stderr)
    if errors:
        return 1
    print("GODOT EXPORT ASSET ALLOWLIST PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
