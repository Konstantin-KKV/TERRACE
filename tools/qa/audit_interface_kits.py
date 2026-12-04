#!/usr/bin/env python3
"""Verify the Design and Expansion kit receipts directly against their original archives."""

import argparse
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET
import zipfile

from audit_production_kit import checked_entries, png_metadata


def unique(items, category):
    names = list(items)
    if len(set(names)) != len(names) or not names:
        raise ValueError(f"Empty or duplicate {category}")
    return names


def check_design(archive, files):
    components = json.loads(archive.read("component_manifest.json"))
    unique((item["id"] for item in components), "component IDs")
    for item in components:
        root = ET.fromstring(archive.read(item["svg"]))
        image = png_metadata(archive.read(item["png"]))
        size = [image["width"], image["height"]]
        if root.tag.split("}")[-1] != "svg" or size != item["size"] or not 0 <= 2 * item["nine_slice_margin"] <= min(size):
            raise ValueError(f"Invalid component dimensions: {item['id']}")
    layouts = {}
    for path in sorted(name for name in files if name.startswith("layouts/") and name.endswith(".json")):
        layout = json.loads(archive.read(path))
        screen = layout["screen"]
        if path != f"layouts/{screen}.json" or f"preview/{screen}.png" not in files:
            raise ValueError(f"Missing preview or invalid screen ID: {path}")
        zones = layout["zones"]
        unique((item["id"] for item in zones), f"{screen} zones")
        for zone in zones:
            x, y, w, h = zone["rect"]
            if min(x, y) < 0 or min(w, h) <= 0 or max(x + w, y + h) > 1.00001:
                raise ValueError(f"Zone outside {screen}: {zone['id']}")
        layouts[screen] = {zone["id"]: zone["rect"] for zone in zones}
    return {"components": len(components), "layouts": layouts,
            "references": sum(path.startswith("references/") for path in files)}


def check_expansion(archive, files):
    manifest = json.loads(archive.read("manifest.json"))
    names = unique((item["path"] for item in manifest), "manifest files")
    if set(names) != set(files) - {"manifest.json"}:
        raise ValueError("Expansion manifest and archive inventory disagree")
    for item in manifest:
        if hashlib.sha256(archive.read(item["path"])).hexdigest() != item["sha256"]:
            raise ValueError(f"Expansion member digest mismatch: {item['path']}")
    scenes = sorted(path for path in files if path.startswith("godot/components/") and path.endswith(".tscn"))
    palettes = json.loads(archive.read("themes/palettes.json"))
    states = unique((item["state"] for item in json.loads(archive.read("qa/state_atlas.json"))), "QA states")
    return {"verified_files": len(names), "release_approved_in_manifest": sum(item["release_approved"] is True for item in manifest),
            "component_scenes": scenes, "themes": sorted(palettes), "states": states,
            "headquarters_image": png_metadata(archive.read("environments/hq_native.png"))}


def audit(path, check):
    with path.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    with zipfile.ZipFile(path) as archive:
        files = checked_entries(archive)
        bad = archive.testzip()
        if bad:
            raise ValueError(f"Invalid CRC: {bad}")
        members = []
        for name, info in sorted(files.items()):
            data = archive.read(info)
            members.append({
                "path": name,
                "bytes": info.file_size,
                "sha256": hashlib.sha256(data).hexdigest(),
                "export_status": "private reference",
                **(png_metadata(data) if name.lower().endswith(".png") else {}),
            })
        return {"sha256": digest, **check(archive, files), "members": members}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("design", type=Path)
    parser.add_argument("expansion", type=Path)
    args = parser.parse_args()
    print(json.dumps({"design": audit(args.design, check_design), "expansion": audit(args.expansion, check_expansion)}, indent=2))
