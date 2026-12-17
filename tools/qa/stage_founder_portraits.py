"""Install only the selected private founder files alongside a local art catalog."""

import argparse
import hashlib
import io
import json
from pathlib import Path
from zipfile import ZipFile

REPO = Path(__file__).resolve().parents[2]
INDEX = REPO / "src/Terrace.Application/Content/regional-founder-photos.json"
CIRCUIT = INDEX.with_name("regional-circuit-portraits.json")
CHOICES = INDEX.with_name("regional-circuit-alternatives.json")
CHOICES_DIGEST = "D4FB75E21CE7B823083A0C2CF6475EB2F7D1FFC5C4EE786124A99C2D76F40570"
CIRCUIT_DIGEST = "AE422CAAC25AD51ACB7D2BE7FD2182BA8153099B77FFE255EA6BE87ADBEA013E"
LIBRARY = "libraries/TERRACE_Portraits_Regional_v0.3.zip"
DIGEST = "1378ee6fda4be9db2697c9e7bead17191658379eef60ae5290ba8c08def39e93"


def circuit_plates():
    source = CIRCUIT.read_text(encoding="utf-8")
    if hashlib.sha256(source.encode()).hexdigest().upper() != CIRCUIT_DIGEST:
        raise ValueError("Unexpected circuit illustration assignments.")
    founders = set()
    for country in ("rhine", "danube"):
        groups = INDEX.with_name(f"regional-{country}-groups.json")
        for group in json.loads(groups.read_text(encoding="utf-8")):
            for i in range(len(group["members"])):
                founders.add(f"30000000-0000-0005-0000-{group['slot'] * 100 + i:012x}")
    plates = json.loads(source)
    if (len(plates) != 264 or len(founders) != len(plates) or
            {plate["Founder"] for plate in plates} != founders or
            {plate["Number"] for plate in plates} != set(range(1, len(plates) + 1))):
        raise ValueError("Missing or repeated founder or plate.")
    return plates


def portrait_options():
    source = CHOICES.read_text(encoding="utf-8")
    if hashlib.sha256(source.encode()).hexdigest().upper() != CHOICES_DIGEST:
        raise ValueError("Unexpected alternative illustration assignments.")
    plates = json.loads(source)
    if len(plates) != 48 or {p["Number"] for p in plates} != set(range(265, 313)):
        raise ValueError("Missing or repeated alternative.")
    return plates


def berezina_plates():
    source = INDEX.with_name("regional-berezina-portraits.json").read_text(encoding="utf-8")
    if hashlib.sha256(source.encode()).hexdigest().upper() != "F324CD0E5F4761367FF1A917474AC2482CF954A77125092599B21C62712DAD69":
        raise ValueError("Unexpected Berezina illustration assignments.")
    plates = json.loads(source)
    groups = json.loads(INDEX.with_name("regional-berezina-groups.json").read_text(encoding="utf-8"))
    founders = {f"30000000-0000-0005-0000-{group['slot'] * 100 + i:012x}"
                for group in groups for i in range(len(group["members"]))}
    if (len(plates) != 48 or len(founders) != len(plates) or {p["Founder"] for p in plates} != founders
            or {p["Number"] for p in plates} != set(range(313, 361))):
        raise ValueError("Missing or repeated Berezina founder or plate.")
    return plates


def reading_plates():
    source = INDEX.with_name("regional-reading-room-portraits.json").read_text(encoding="utf-8")
    if hashlib.sha256(source.encode()).hexdigest().upper() != "49C71C5CE08EAA57456C8BEFE0FA31E15624A198DB48CFF414DC2545BC508BF1":
        raise ValueError("Unexpected reading room illustration assignments.")
    plates = json.loads(source)
    if [(p["Founder"], p["Number"]) for p in plates] != [
            (f"7a180000-0000-0121-0000-{i:012}", 360 + i) for i in range(1, 4)]:
        raise ValueError("Unknown reader or plate number.")
    return plates


def neretva_plates():
    source = INDEX.with_name("regional-neretva-portraits.json").read_text(encoding="utf-8")
    if hashlib.sha256(source.encode()).hexdigest().upper() != "46C764C329A99FDA6FB5D4DEB26CFEDD8A0982E57E05B7CF61EFF01D7DE2CDA5":
        raise ValueError("Unexpected Neretva illustration assignments.")
    plates = json.loads(source)
    groups = json.loads(INDEX.with_name("regional-neretva-groups.json").read_text(encoding="utf-8"))
    people = [f"30000000-0000-0005-0000-{group['slot'] * 100 + i:012x}"
              for group in groups for i in range(len(group["members"]))]
    if (len(people) != 56 or [p["Founder"] for p in plates] != people or
            [p["Number"] for p in plates] != list(range(364, 420))):
        raise ValueError("Unknown Neretva member or print number.")
    return plates


def selections(kit, circuit=False, choices=False, berezina=False, readers=False, neretva=False):
    with ZipFile(kit) as source:
        entry = source.getinfo(LIBRARY)
        if entry.file_size != 151922351:
            raise ValueError("Unexpected portrait library size.")
        blob = source.read(entry)
    if hashlib.sha256(blob).hexdigest() != DIGEST:
        raise ValueError("Use the original Production Kit 1.0 portrait library.")
    selected = {}
    originals = json.loads(INDEX.read_text(encoding="utf-8"))
    circuit = circuit or choices or berezina or readers or neretva
    seen = {plate["Sha256"] for plate in originals} if circuit else set()
    if choices or berezina or readers or neretva:
        seen.update(plate["Sha256"] for plate in circuit_plates())
    if berezina or readers or neretva:
        seen.update(plate["Sha256"] for plate in portrait_options())
        plates = berezina_plates()
        if readers or neretva:
            seen.update(plate["Sha256"] for plate in plates)
            plates = reading_plates()
            if neretva:
                seen.update(plate["Sha256"] for plate in plates)
                plates = neretva_plates()
    else:
        plates = portrait_options() if choices else circuit_plates() if circuit else originals
    with ZipFile(io.BytesIO(blob)) as archive:
        registry = json.loads(archive.read("portrait_registry.json"))
        by_id = {p["id"]: p for p in registry["portraits"]}
        for plate in plates:
            key = plate["Artwork"] if circuit else f"global_{plate['Number']:03d}"
            record = by_id[key]
            collection = record["collection"]
            name = f"P-{plate['Number']:03d}.png" if circuit else key + ".png"
            if circuit:
                index = int(key.rsplit("_", 1)[-1]) - 1
                if (collection == "global" or not 0 <= index < 32 or
                        record["source"] != f"sources/{collection}_batch02.png" or
                        record["source_cell"] != list(divmod(index, 8)) or record["review_status"] != "pending"):
                    raise ValueError(f"Incorrect source for {key}")
            if (plate["ReleaseAllowed"] is not False or record["fictional"] is not True
                    or record["allowed_regions"] != ["*"] or (not circuit and collection != "global")
                    or record["path"] != f"portraits/{collection}/{key}.png"
                    or (record["width"], record["height"]) != (256, 256)):
                raise ValueError(f"Incorrect review metadata for {key}")
            data = archive.read(record["path"])
            digest = hashlib.sha256(data).hexdigest().upper()
            if digest != plate["Sha256"] or digest in seen:
                raise ValueError(f"Unexpected or duplicate image for {key}")
            seen.add(digest)
            selected[name] = data
    return selected


def install(kit, library, circuit=False, choices=False, berezina=False, readers=False, neretva=False):
    library = library.resolve(strict=True)
    client = (REPO / "src/Terrace.Client").resolve()
    if library.is_relative_to(client) or not (library / "interface-v2/index.json").is_file():
        raise ValueError("Supply the external development library containing interface-v2.")
    target = library / "portraits" / ("circuit" if circuit or choices or berezina or readers or neretva else "founders")
    if target.resolve() != target:
        raise ValueError("Refusing to follow a linked portrait folder.")
    images = selections(kit, circuit, choices, berezina, readers, neretva)
    for name, data in images.items():
        path = target / name
        if path.is_symlink() or (path.exists() and path.read_bytes() != data):
            raise FileExistsError(f"Will not replace {name}.")
    target.mkdir(exist_ok=True, parents=True)
    installed = 0
    for name, data in images.items():
        path = target / name
        if not path.exists():
            with path.open("xb") as output:
                output.write(data)
            installed += 1
        if path.read_bytes() != data:
            raise ValueError(f"Verification failed for {name}.")
    print(f"FOUNDER LIBRARY PASS {len(images)} checked, {installed} new. Internal review only.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kit", type=Path)
    parser.add_argument("library", type=Path)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--choices", action="store_true", help="Stage only the 48 optional personal alternatives.")
    mode.add_argument("--circuit", action="store_true", help="Stage only the 264 linked circuit illustrations.")
    mode.add_argument("--berezina", action="store_true", help="Stage only the 48 Berezina illustrations.")
    mode.add_argument("--readers", action="store_true", help="Stage only the three Berlin reading room illustrations.")
    mode.add_argument("--neretva", action="store_true", help="Stage only the 56 Neretva illustrations.")
    args = parser.parse_args()
    install(args.kit, args.library, args.circuit, args.choices, args.berezina, args.readers, args.neretva)
