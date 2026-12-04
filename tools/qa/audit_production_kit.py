#!/usr/bin/env python3
"""Build a local, asset-level review index without extracting anything into Godot."""

import argparse
from array import array
from collections import Counter
import hashlib
from io import BytesIO
import json
import math
from pathlib import Path, PurePosixPath
import re
import stat
import struct
import sys
import unicodedata
import wave
import xml.etree.ElementTree as ET
import zipfile


def checked_entries(archive):
    seen = set()
    for entry in archive.infolist():
        name = entry.filename.rstrip("/")
        path = PurePosixPath(name)
        key = unicodedata.normalize("NFC", name).casefold()
        if (not name or path.is_absolute() or path.as_posix() != name
                or ".." in path.parts or re.search(r'[\\:\x00-\x1f]', name)
                or key in seen or stat.S_ISLNK(entry.external_attr >> 16)):
            raise ValueError(f"Unsafe or ambiguous ZIP member: {entry.filename!r}")
        seen.add(key)
    return {entry.filename: entry for entry in archive.infolist() if not entry.is_dir()}


def png_metadata(raw):
    if not raw.startswith(b"\x89PNG\r\n\x1a\n") or raw[12:16] != b"IHDR":
        raise ValueError("Invalid PNG header")
    width, height, _, colour = struct.unpack_from(">IIBB", raw, 16)
    if not (width and height):
        raise ValueError("Empty PNG dimensions")
    return {"width": width, "height": height, "alpha_channel": colour in (4, 6)}


def jpeg_metadata(raw):
    if not raw.startswith(b"\xff\xd8") or not raw.endswith(b"\xff\xd9"):
        raise ValueError("Invalid JPEG markers")
    stream = BytesIO(raw)
    stream.seek(2)
    while stream.read(1) == b"\xff":
        marker = stream.read(1)
        while marker == b"\xff":
            marker = stream.read(1)
        length, = struct.unpack(">H", stream.read(2))
        if length < 2:
            break
        if marker in tuple(bytes([x]) for x in (0xC0, 0xC1, 0xC2, 0xC3, 0xC9, 0xCA)):
            _, height, width = struct.unpack(">BHH", stream.read(5))
            return {"width": width, "height": height, "alpha_channel": False}
        if marker == b"\xda":
            break
        stream.seek(length - 2, 1)
    raise ValueError("JPEG size could not be decoded")


def wav_metadata(raw):
    with wave.open(BytesIO(raw), "rb") as sound:
        channels, width, rate, frames, _, _ = sound.getparams()
        data = sound.readframes(frames)
    if len(data) != frames * width * channels or not frames:
        raise ValueError("Short or empty WAV payload")
    result = {"channels": channels, "sample_width": width, "sample_rate": rate, "frames": frames}
    if width == 2:
        pcm = array("h", data)
        if sys.byteorder != "little":
            pcm.byteswap()
        result["full_scale_samples"] = sum(value in (-32768, 32767) for value in pcm)
        result["loop_edge_delta"] = max(abs(pcm[i] - pcm[i - channels]) for i in range(channels))
        mean_square = sum(value * value for value in pcm) / len(pcm)
        peak = max(map(abs, pcm))
        result["sample_peak_dbfs"] = round(20 * math.log10(peak / 32768), 2) if peak else None
        result["rms_dbfs"] = round(10 * math.log10(mean_square / (32768 ** 2)), 2) if mean_square else None
    return result


def metadata(ext, raw):
    if ext == ".png":
        return png_metadata(raw)
    if ext in {".jpg", ".jpeg"}:
        return jpeg_metadata(raw)
    if ext == ".wav":
        return wav_metadata(raw)
    if ext in {".json", ".geojson"}:
        json.loads(raw)
    if ext == ".svg":
        doc = ET.fromstring(raw)
        if doc.tag.rsplit("}", 1)[-1] != "svg":
            raise ValueError("Root is not SVG")
        suspect = any(
            node.tag.rsplit("}", 1)[-1] in {"script", "foreignObject"}
            or any(attr.lstrip().lower().startswith(("http:", "https:", "file:", "//"))
                   for attr in node.attrib.values())
            for node in doc.iter()
        )
        return {"view_box": doc.get("viewBox"), "requires_svg_review": suspect}
    return {}


def inspect_record(raw, parent, name, category, seen):
    relative = f"{parent}!/{name}" if parent else name
    suffix = PurePosixPath(name).suffix.lower()
    digest = hashlib.sha256(raw).hexdigest()
    record = {
        "id": hashlib.sha256(relative.encode("utf-8")).hexdigest()[:24],
        "category": category, "source": relative, "format": suffix.lstrip("."),
        "sha256": digest, "size_bytes": len(raw), "runtime_path": None,
        "review": "pending", "release_allowed": False,
    }
    if digest in seen:
        record["duplicate_of"] = seen[digest]
    else:
        seen[digest] = record["id"]
    try:
        record.update(metadata(suffix, raw))
        record["quality"] = "structural checks only"
    except (ValueError, EOFError, struct.error, ET.ParseError, wave.Error) as error:
        record["quality"] = "invalid or unsupported"
        record["issue"] = str(error)
    return record


def check_audio_registry(registry, records):
    sounds = {str(record["source"]).partition("!/")[2]: record for record in records if record["format"] == "wav"}
    registered = set()
    for item in registry:
        name = item["path"]
        if name in registered or name not in sounds:
            raise ValueError(f"Duplicate or absent WAV in the audio registry: {name}")
        registered.add(name)
        record = sounds[name]
        if (record["sample_rate"] != item["sample_rate"] or record["channels"] != item["channels"]
                or abs(record["frames"] / record["sample_rate"] - item["duration_seconds"]) > 0.02):
            raise ValueError(f"Audio registry properties differ from the checked waveform: {name}")
        record["loop_declared"] = item["loop"]
    if registered != sounds.keys():
        raise ValueError("The audio registry omits WAV files")


def audit(source):
    seen, assets, receipts = {}, [], []
    with zipfile.ZipFile(source) as outer:
        entries = checked_entries(outer)
        manifest = json.loads(outer.read("ASSET_MANIFEST.json"))
        for declared in manifest["libraries"]:
            name = declared["path"]
            raw = outer.read(entries[name])
            if hashlib.sha256(raw).hexdigest() != declared["sha256"]:
                raise ValueError(f"Library hash mismatch: {name}")
            with zipfile.ZipFile(BytesIO(raw)) as nested:
                files = checked_entries(nested)
                if len(nested.infolist()) != declared["entries"]:
                    raise ValueError(f"Library entry count mismatch: {name}")
                category = PurePosixPath(name).stem
                start = len(assets)
                for entry in sorted(files):
                    assets.append(inspect_record(nested.read(files[entry]), name, entry, category, seen))
                if "audio_registry.json" in files:
                    check_audio_registry(json.loads(nested.read(files["audio_registry.json"])), assets[start:])
                receipts.append({"source": name, "files": len(assets) - start, "archive_entries": declared["entries"]})
        for declared in manifest["references"]:
            name = declared["path"]
            assets.append(inspect_record(outer.read(entries[name]), "", name, "composition-reference", seen))
        # Reading the metadata also checks its ZIP CRC.
        libraries = {record["source"] for record in receipts}
        for name in sorted(entries.keys() - libraries - {entry["path"] for entry in manifest["references"]}):
            assets.append(inspect_record(outer.read(entries[name]), "", name, "kit-metadata", seen))
    counts = Counter(item["format"] for item in assets)
    return {"release_allowed_by_default": False, "formats": dict(sorted(counts.items())),
            "libraries": receipts, "files": assets}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kit", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    inventory = audit(args.kit)
    with args.output.open("x", encoding="utf-8") as output:
        json.dump(inventory, output, ensure_ascii=False, indent=2)
        output.write("\n")
    print(f"Audited {len(inventory['files'])} files in {len(inventory['libraries'])} verified libraries.")


if __name__ == "__main__":
    main()
