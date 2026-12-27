#!/usr/bin/env python3
"""Fail packaging when unreviewed content appears under the Godot source project."""

import argparse
import hashlib
import json
import os
import re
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


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--qa-script", type=Path, help="Admit one packaged QA script by matching its source bytes.")
    args = parser.parse_args()
    if not args.project.is_dir():
        parser.error("project must be a directory")
    errors = check(args.project, args.manifest, args.qa_script)
    for error in errors:
        print(error, file=sys.stderr)
    if errors:
        return 1
    print("GODOT EXPORT ASSET ALLOWLIST PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
