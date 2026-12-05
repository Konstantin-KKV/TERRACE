"""Install the three owner-supplied art kits into the private Godot data directory."""
import argparse
import hashlib
from io import BytesIO
import json
from pathlib import Path
import tempfile
from zipfile import ZipFile

KIT_HASHES = {
    "production": "6fd648c8176b5ead7e2978e9a822ac9306d3845f719e8cfaa4209d2aa833ec8e",
    "design": "741baed8c73e7e7a3c2bc394769aa5c11f88384c993fc20ca506fdb6b6e2e335",
    "expansion": "540fbb14d1e5460265ccc33b749511d9c7fd37fb85598f43e1cb5e18013e0f6c",
}


def pictures(kind, archive):
    if kind == "production":
        return {"prod_" + Path(n).stem: n for n in archive.namelist() if n.startswith("references/") and n.endswith(".png")}
    if kind == "expansion":
        return {"hq_native": "environments/hq_native.png", **{
            "material_" + Path(n).stem: n for n in archive.namelist() if n.startswith("materials/") and n.endswith(".png")}}
    refs = sorted(n for n in archive.namelist() if n.startswith("references/") and n.endswith(".png"))
    return {**{f"ref{i:02d}": n for i, n in enumerate(refs, 1)},
            **{item["id"]: item["png"] for item in json.loads(archive.read("component_manifest.json"))}}


def atomic_write(path, data):
    with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as out:
        out.write(data)
        tmp = Path(out.name)
    tmp.replace(path)


def install_png(destination, index, key, data):
    sha = hashlib.sha256(data).hexdigest()
    path = destination / (key + ".png")
    if not path.exists() or hashlib.sha256(path.read_bytes()).hexdigest() != sha:
        atomic_write(path, data)
    index[key] = sha


def stage(destination, sources):
    destination.mkdir(parents=True, exist_ok=True)
    index = {}
    for kind, source in sources.items():
        with source.open("rb") as stream:
            if hashlib.file_digest(stream, "sha256").hexdigest() != KIT_HASHES[kind]:
                raise ValueError(f"{kind}: this file does not match the reviewed kit")
        with ZipFile(source) as archive:
            for key, name in pictures(kind, archive).items():
                install_png(destination, index, key, archive.read(name))
            if kind == "production":
                member = "libraries/TERRACE_World_Assets_v0.2_legal_review.zip"
                with ZipFile(BytesIO(archive.read(member))) as library:
                    install_png(destination, index, "stadium_mountain_ground", library.read("assets/stadiums/row4_01.png"))
                    if destination.name != "interface-v1":
                        for key, file in (("world_station_platform", "row1_01"),
                                          ("world_station_hall", "row3_02"),
                                          ("world_ground_gate", "row2_01")):
                            install_png(destination, index, key, library.read(f"assets/city/{file}.png"))
                with ZipFile(BytesIO(archive.read("libraries/TERRACE_UI_Iconography_v0.1.zip"))) as icons:
                    for member in ("club/hq", "people/council", "club/stadium", "relations/iceberg", "club/banner",
                                   "club/museum", "world/map", "finance/ledger"):
                        install_png(destination, index, "icon_" + Path(member).name, icons.read(f"png/{member}_base.png"))
    receipt = json.dumps(index, sort_keys=True, separators=(",", ":")).encode()
    atomic_write(destination / "index.json", receipt)
    print(f"{len(index)} source PNGs staged; catalog SHA-256 {hashlib.sha256(receipt).hexdigest()}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in KIT_HASHES:
        parser.add_argument("--" + key, required=True, type=Path)
    parser.add_argument("--destination", required=True, type=Path)
    args = parser.parse_args()
    stage(args.destination, {key: getattr(args, key) for key in KIT_HASHES})
