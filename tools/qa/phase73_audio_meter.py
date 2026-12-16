#!/usr/bin/env python3
"""Measure genuine Godot PCM captures or audit the three development-only recordings."""
import argparse
import array
import csv
import hashlib
import json
import math
import os
from pathlib import Path
import struct
import sys
import wave


def chunks(path):
    if path.suffix.lower() == ".wav":
        with wave.open(str(path), "rb") as stream:
            if stream.getsampwidth() != 2 or stream.getcomptype() != "NONE":
                raise ValueError("Expected uncompressed 16-bit WAV")
            yield stream.getframerate(), stream.getnchannels()
            while data := stream.readframes(65536):
                yield data
        return
    # Godot Movie Maker writes MJPEG + interleaved stereo PCM in RIFF AVI.
    # Skip the image packets rather than reading a full multi-minute movie into memory.
    with path.open("rb") as stream:
        header = stream.read(65536)
        if not (header.startswith(b"RIFF") and header[8:12] == b"AVI "):
            raise ValueError("Expected Godot Movie Maker AVI or WAV")
        fmt = header.index(b"strf", header.index(b"auds")) + 8
        encoding, channels, rate, _, _, width = struct.unpack_from("<HHIIHH", header, fmt)
        if encoding != 1 or width != 16:
            raise ValueError("Missing PCM16 audio track")
        yield rate, channels
        frame_count, packet_bytes = 0, 0
        frame_us, _, _, _, declared = struct.unpack_from("<5I", header, header.index(b"avih") + 8)
        stream.seek(header.index(b"movi") + 4)
        while chunk := stream.read(8):
            name, size = struct.unpack("<4sI", chunk)
            if name == b"idx1":
                break
            if name in {b"00db", b"00dc"}:
                frame_count += 1
            if name == b"01wb":
                packet_bytes += size
                data = stream.read(size)
                if len(data) != size:
                    raise ValueError("Truncated audio")
                yield data
                stream.seek(size % 2, os.SEEK_CUR)
            else:
                stream.seek(size + size % 2, os.SEEK_CUR)
        video_seconds = frame_count * frame_us / 1e6
        audio_seconds = packet_bytes / (channels * rate * 2)
        if frame_count != declared or frame_count < 1 or abs(video_seconds - audio_seconds) > max(.1, video_seconds * .0001):
            raise ValueError(f"Inconsistent movie header or duration {declared} / {frame_count} / {audio_seconds}")


def meter(path, stereo=True):
    packets = chunks(path)
    rate, channels = next(packets)
    if stereo and channels != 2:
        raise ValueError("Expected stereo capture")
    peak = frames = full_scale = different = 0
    energy = [0] * channels
    for packet in packets:
        if len(packet) % (2 * channels):
            raise ValueError("Partial PCM frame")
        pcm = array.array("h")
        pcm.frombytes(packet)
        if sys.byteorder == "big":
            pcm.byteswap()
        frames += len(pcm) // channels
        if not pcm:
            continue
        peak = max(peak, abs(min(pcm)), max(pcm))
        full_scale += pcm.count(-32768) + pcm.count(32767)
        for channel in range(channels):
            energy[channel] += sum(x * x for x in pcm[channel::channels])
        if stereo and pcm[::2] != pcm[1::2]:
            different += 1
    if not frames or not min(energy) or full_scale or (stereo and not different):
        raise ValueError(f"{path} missing audio, silent/duplicated channel or full-scale samples ({full_scale})")
    return dict(file=path.name, hz=rate, channels=channels, seconds=round(frames / rate, 3),
                peak=peak, peak_dbfs=round(20 * math.log10(peak / 32768), 2), full_scale=full_scale,
                rms_dbfs=[round(10 * math.log10(total / frames / 32768**2), 2) for total in energy])


def audit(folder):
    receipt = json.loads((folder / "1.0/selection.json").read_text())
    root = Path(__file__).resolve().parents[2]
    with (root / "docs/production/PHASE_6_ASSETS.csv").open(encoding="utf-8-sig") as file:
        registry = {row["Path"]: row for row in csv.DictReader(file)}
    files = sorted(p.relative_to(folder).as_posix() for p in folder.rglob("*")
                   if p.suffix.lower() in {".wav", ".ogg", ".mp3", ".flac", ".m4a", ".aac", ".opus", ".aiff", ".aif"})
    if files != ["1.0/room.wav", "1.0/small_active.wav", "1.0/train.wav"]:
        raise ValueError("Library changed. Reconcile available recordings before relying on the audio report.")
    for name in files:
        path = folder / name
        sha = hashlib.sha256(path.read_bytes()).hexdigest()
        row = registry[name]
        entry, = [r for r in receipt if r["file"] == path.name]
        if not (row["Identifier"].lower() == sha == entry["sha256"].lower()
                and row["Eligibility"] == "development-only" and row["Release"] == "False"
                and entry["release_allowed"] is False):
            raise ValueError(f"Digest or eligibility changed for {name}")
        yield dict(**meter(path, False), sha256=sha, source=entry["member"], eligibility=row["Eligibility"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("captures", nargs="*", type=Path)
    parser.add_argument("--library", type=Path)
    args = parser.parse_args()
    if not args.captures and not args.library:
        parser.error("Provide a native capture or --library")
    if args.library:
        for record in audit(args.library):
            print(json.dumps(record))
    for capture in args.captures:
        print(json.dumps(dict(**meter(capture), directory=capture.parent.name)))
