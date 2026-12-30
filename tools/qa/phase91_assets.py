"""Reconcile local development images with the venue bindings in the active game.
No files from the private library are copied. Source files and identity survive framing.
"""
import argparse
import csv
import hashlib
import io
import json
from pathlib import Path
import re
import struct

ROOT = Path(__file__).resolve().parents[2]
DOC = ROOT / "docs/production"
CORE = ROOT / "src/Terrace.Core"
CLIENT = ROOT / "src/Terrace.Client"
VIEWS = "phase5/06_STADIUM_RENDERER"
ROOMS = "phase5/05_ENVIRONMENT_ASSETS"
KIT = "interface-v2"


def require(condition, detail):
    if not condition:
        raise ValueError(detail)


def venues():
    plan = (CORE / "StadiumPlan.cs").read_text()
    templates = re.findall(r'new StadiumPlan\("([\w-]+)"', plan)
    wharf = re.search(r'WorldVenue Wharf = .*?Guid.Parse\("([\da-f-]+)"', (CORE / "GroundHeritage.cs").read_text())[1]
    plates = {key: templates[int(index)] for key, index in
              re.findall(r'"([\da-f-]{36})" => Templates\[(\d+)\]', plan)}
    plates[wharf] = templates[int(re.search(r'ground == GroundTransfer.Wharf.Id => Templates\[(\d+)\]', plan)[1])]
    ledger = (CORE / "StandEdition.cs").read_text().replace("GroundTransfer.Wharf.Id.Value", 'Guid.Parse("' + wharf + '")')
    traditions = dict(re.findall(r'\[Guid.Parse\("([\da-f-]+)"\)\] = new\("([\w-]+)"', ledger))
    require(set(plates) == set(traditions) and set(plates.values()) == set(templates) and len(plates) == 7, plates)
    return [(v, traditions[v], plate) for v, plate in sorted(plates.items())]


def build(register, library):
    with register.open(encoding="utf-8-sig", newline="") as stream:
        assets = list(csv.DictReader(stream))
    data = {a["library_path"]: a for a in assets}
    require(len(data) == len(assets) == 688, "reconcile the current local asset register")
    for path, row in data.items():
        file = (library / path).resolve()
        require(library.resolve() in file.parents, path)
        require(row["scope"] == "development-only" and row["release"] == "False", path)
        require(hashlib.sha256(file.read_bytes()).hexdigest().upper() == row["edition_sha256"].upper(), path)
    index = json.loads((library / KIT / "index.json").read_text())
    scene = (CLIENT / "StandSectionProof.cs").read_text()
    kit = (CLIENT / "TerraceKitArt.cs").read_text()
    require(data[KIT + "/index.json"]["edition_sha256"].lower() in kit, "client index changed")
    table, requests = [], []

    def bind(ground, place, route, subject, path, detail, ask):
        row = data[path]
        sha = row["edition_sha256"].upper()
        if path.startswith(KIT + "/"):
            require(index[Path(path).stem].upper() == sha, path)
        else:
            require(sha in (scene if path.startswith(VIEWS) else kit), path)
        with (library / path).open("rb") as stream:
            header = stream.read(24)
        require(header[:8] == b"\x89PNG\r\n\x1a\n", path)
        w, h = struct.unpack(">II", header[16:24])
        tag = f"ART-{len(requests)+1:02}"
        table.append([tag, ground, place, route, subject, path, f"{w}x{h}", sha, row["source"],
                      row["source_record"], row["rights"], row["commercial_clearance"], row["scope"], detail])
        requests.append([tag, place, subject, path, ask, row["credit"], row["commercial_clearance"], "internal only"])

    for venue, tradition, plate in venues():
        desc = "Общий план с другой ареной" if plate == "modern-arena" else "Типовая модель вымышленного стадиона"
        ask = "Собственный вид и фасад с адресной привязкой" if plate == "modern-arena" else "Права на вид сектора и отдельный вид входа"
        bind(venue, tradition, "fixture / programme / attended ticket", "Ground", f"{VIEWS}/{plate}.png", desc, ask)
    for name, subject, route, ask in [
        ("world_station_hall", "Station", "paid rail / album", "Вестибюль станции отправления и ID города"),
        ("world_station_platform", "Platform", "rail leg / programme / album", "Перрон по адресу и дате маршрута"),
        ("ref16", "Coach", "coach leg / programme / album", "Вместо фрагмента 181×162 нужен отдельный автобус в высоком разрешении"),
        ("world_ground_gate", "Turnstiles", "gate / album", "Входы по ID арены. Не определять город по общему входу"),
        ("ref01", "Celebration / AfterWhistle", "result detail", "Реакции без предположений об оплаченных эффектах"),
        ("ref02", "HomeEnd", "home detail", "Домашний сектор с атрибутикой владельца"),
        ("ref13", "Terrace", "terrace detail", "Общий план без привязки к стадиону"),
        ("ref16", "Flags", "complete flags / album", "Сверять изготовленный тираж с редакцией в заказе"),
        ("ticket", "Stub", "ticket", "Разрешение на фактуру отрывного билета"),
        ("museum_label", "Label", "accession / collection", "Разрешение на музейную этикетку"),
        ("material_cloth", "Swatch", "cutting pattern", "Разрешение на фактуру полотна"),
        ("material_paper", "Study", "programme", "Разрешение на фактуру бумаги"),
        ("material_graphite", "Backing", "display", "Разрешение на подложку")]:
        bind("", "shared", route, subject, f"{KIT}/{name}.png", "Общая иллюстрация или материал", ask)
    for name in sorted(p for p in data if p.startswith(ROOMS + "/") and p.endswith(".png")):
        bind("", "shared", "room reference / accession" if not Path(name).stem[0].isdigit() else "HQ level reference",
             Path(name).stem, name, "Интерьер, без документальной привязки", "Уточнить авторство интерьера и права")
    requests.append(["ART-REG", "unassigned", "regional", "", "Утверждённые сцены по ID стадиона и станции. Пока только иллюстрация или гравюра", "unknown", "pending", "no dedicated plate"])
    return {
        "ASSET_BINDINGS": [["request", "venue_id", "place", "route", "subject", "library_path", "original_px",
                            "sha256", "source", "record", "rights", "commercial_clearance", "scope", "attribution"]] + table,
        "ASSET_GAPS": [["id", "place", "subject", "current_reference", "need", "credit", "commercial_clearance", "restriction"]] + requests
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("register", type=Path)
    parser.add_argument("library", type=Path)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    for name, rows in build(args.register, args.library).items():
        target = DOC / f"PHASE_9_1_{name}.csv"
        text = io.StringIO()
        csv.writer(text, lineterminator="\n").writerows(rows)
        if args.write:
            target.write_text(text.getvalue(), encoding="utf-8")
        require(target.read_text(encoding="utf-8") == text.getvalue(), f"stale {name}")
        print(name, len(rows) - 1)


if __name__ == "__main__":
    main()
