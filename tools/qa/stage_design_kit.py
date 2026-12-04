"""Install the design review selection outside the Godot export and write a local contact sheet."""

import argparse
import hashlib
import html
import json
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile

SELECTION = {
    "Portraits_Regional": [f"portraits/global/global_{i:03}.png" for i in range(1, 9)],
    "World_Assets": ["assets/hq/east_europe_level1.png", "assets/hq/east_europe_level3.png"],
    "Stadium_Layouts": [f"{family}/{family}_01.{ext}" for family in ("english_rectangular", "athletics_oval")
                        for ext in ("json", "png")],
    "Heritage": [f"png/{item}_01.png" for item in ("ticket", "fanzine", "scarf", "passport")],
    "Club_Identity": ["fictional_badges/fictional_badges_01.png", "fictional_badges/fictional_badges_16.png"],
    "UI_Iconography": ["png/club/ticket_base.png", "png/club/ticket_confirmed.png"],
    "Tifo_Creator": ["banner/p3_7.png", "mosaic/p3_7.png"],
    "Cartography": ["markers/hq_normal.png", "markers/away_muted.png"],
    "Audio": ["hq/room.wav", "transport/train.wav", "stadium/small_active.wav"],
}


def stage(kit, destination):
    destination = destination.resolve()
    repo = Path(__file__).resolve().parents[2]
    if destination.is_relative_to(repo):
        raise ValueError("Choose a review directory outside the repository.")
    destination.mkdir(parents=True, exist_ok=True)
    records = []
    figures = []
    with ZipFile(kit) as outer:
        libraries = json.loads(outer.read("ASSET_MANIFEST.json"))["libraries"]
        for family, members in SELECTION.items():
            entry = next(item for item in libraries if "/TERRACE_" + family + "_" in item["path"])
            blob = outer.read(entry["path"])
            if hashlib.sha256(blob).hexdigest() != entry["sha256"]:
                raise ValueError(f"Library digest differs: {family}")
            with ZipFile(BytesIO(blob)) as library:
                for member in members:
                    data = library.read(member)
                    name = Path(member).name
                    if family == "Tifo_Creator":
                        name = member.replace("/", "-")
                    (destination / name).write_bytes(data)
                    records.append(dict(library=entry["path"], member=member, file=name,
                                        sha256=hashlib.sha256(data).hexdigest(), release_allowed=False))
                    if name.endswith(".png"):
                        figures.append(f'<figure><img src="{name}"><figcaption>{html.escape(family)} · {html.escape(member)}</figcaption></figure>')
                    elif name.endswith(".wav"):
                        figures.append(f'<figure><audio controls preload="none" src="{name}"></audio><figcaption>{html.escape(member)}</figcaption></figure>')
    (destination / "selection.json").write_text(json.dumps(records, indent=2))
    (destination / "index.html").write_text('<meta charset="utf-8"><title>TERRACE · Production Kit</title><style>body{background:#242629;color:#f0ede7;font:14px system-ui;display:flex;flex-wrap:wrap}figure{width:242px;margin:12px}img{width:100%;height:145px;object-fit:contain}figcaption{overflow-wrap:anywhere}</style>' + ''.join(figures))
    print(f"{len(records)} reviewed source candidates staged at {destination}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kit", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    stage(args.kit, args.destination)
