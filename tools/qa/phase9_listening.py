"""Private listening packet, assembled only from the isolated Godot routes."""
import argparse
import csv
import hashlib
import io
import re
import zipfile
from pathlib import Path

from phase73_audio_meter import meter
from phase9_review_clock import launch, require

# These are original project ambiences or existing internal playback. Never
# include staged recordings, device profiles, saves, logs or extracted art.
SEQUENCE = ("rooms", "road", "rail", "silent", "pulse", "echo", "cloth", "broken", "still", "road-loop", "rail-loop")


def table(fields, rows):
    stream = io.StringIO(newline="")
    writer = csv.DictWriter(stream, fieldnames=fields, lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)
    return stream.getvalue().encode("utf-8-sig")


def pick(root, name, markers):
    log = (root/"run.log").read_text(encoding="utf-8")
    require("ERROR:" not in log and all(m in log for m in markers), f"Invalid {root.name} route")
    require(" kit " not in log and "layer-probe" not in log and "REACTION PROBE" not in log, "Unapproved source")
    path = root/name
    require(not path.is_symlink() and path.is_file() and 44 < path.stat().st_size < 24*1024**2, "Bad recording")
    return path


def sources(args):
    lang = args.language
    yield pick(args.rooms, "native.wav", ("GODOT ROOM TAKE PASS", "GODOT PHASE73 AUDIO PASS "+lang.upper(),
        "AUDIO Stadium procedural", "AUDIO Headquarters procedural", "AUDIO Workshop procedural"))
    for mode, key in (("road", "Road"), ("rail", "Travel")):
        folder = args.transport / f"{mode}-fallback-{lang}"
        yield pick(folder, "trip.wav", ("GODOT TRANSPORT MIX PASS", "GODOT TRAVEL FADER PASS " + key,
            "BED " + key + " Travel procedural", "GODOT BALANCE PASS " + lang.upper()))
    for case in SEQUENCE[3:9]:
        folder = args.replays / f"{case}-{lang}"
        launch(folder)
        yield pick(folder, "review.wav", ("GODOT REVIEW CLOCK PASS", "GODOT CHORUS PASS", "CLOCK MARK Play"))
    for mode, key in (("road", "Road"), ("rail", "Travel")):
        yield pick(args.transport/f"{mode}-fallback-{lang}", key+".wav",
                   ("BED " + key + " Travel procedural", "GODOT TRANSPORT MIX PASS"))


def assemble(args):
    require(re.fullmatch(r"[a-f0-9]{40}",args.commit), "Use exact source revision")
    payload, meta = {}, []
    items = list(sources(args))
    require(len(items)==len(SEQUENCE), "Missing recording")
    for number, (kind, path) in enumerate(zip(SEQUENCE, items), start=1):
        info = meter(path, stereo=kind!="rail-loop")
        loop = kind.endswith("-loop")
        require(info["hz"] == (22050 if loop else 44100), "Unexpected rate")
        require(info["channels"] == (1 if kind=="rail-loop" else 2), "Unexpected channels")
        require(info["seconds"] == 12 if loop else info["seconds"] > 4, "Short capture")
        name = f"listen/{number:02d}.wav"
        data = payload[name] = path.read_bytes()
        meta.append(dict(track=name, scenario=kind, source="procedural loop" if loop else "native Master",
                         build=args.commit, language=args.language, hz=info["hz"], channels=info["channels"],
                         seconds=info["seconds"], peak_dbfs=info["peak_dbfs"], full_scale=info["full_scale"],
                         sha256=hashlib.sha256(data).hexdigest()))
    require(len({i["sha256"] for i in meta}) == len(meta), "Repeated recording")
    payload["after-listening.csv"] = table(meta[0].keys(),meta)
    fields = ["track", "time / время", "heard / что слышно", "scene / сцена", "comfort / комфорт",
              "repeat / повтор", "issue or preference / дефект или вкус", "notes / заметки"]
    payload["notes.csv"] = table(fields, [dict(track=f"{i:02d}") for i in range(1,len(meta)+1)])
    payload["START.md"] = (Path(__file__).resolve().parents[2]/"docs/qa/PHASE_9_LISTENING.md").read_bytes()
    return payload


def save(payload, destination):
    with zipfile.ZipFile(destination, "x", compression=zipfile.ZIP_DEFLATED, compresslevel=4) as archive:
        for name, data in payload.items():
            archive.writestr(name, data)
    with zipfile.ZipFile(destination) as archive:
        require(archive.testzip() is None and archive.namelist()==list(payload), "Packet damaged")
        for name,data in payload.items():
            require(archive.read(name)==data, "Source mismatch")
    print(destination.name, destination.stat().st_size, hashlib.sha256(destination.read_bytes()).hexdigest())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("transport","replays","rooms","out"):
        parser.add_argument("--"+key, required=True, type=Path)
    parser.add_argument("--language", choices=("ru","en"), required=True)
    parser.add_argument("--commit", required=True)
    options = parser.parse_args()
    save(assemble(options), options.out)
