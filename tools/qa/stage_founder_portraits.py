"""Install only the selected private founder files alongside a local art catalog."""

import argparse
import hashlib
import io
import json
from pathlib import Path
from zipfile import ZipFile

REPO = Path(__file__).resolve().parents[2]
INDEX = REPO / "src/Terrace.Application/Content/regional-founder-photos.json"
LIBRARY = "libraries/TERRACE_Portraits_Regional_v0.3.zip"
DIGEST = "1378ee6fda4be9db2697c9e7bead17191658379eef60ae5290ba8c08def39e93"


def selections(kit):
    with ZipFile(kit) as source:
        entry = source.getinfo(LIBRARY)
        if entry.file_size != 151922351:
            raise ValueError("Unexpected portrait library size.")
        blob = source.read(entry)
    if hashlib.sha256(blob).hexdigest() != DIGEST:
        raise ValueError("Use the original Production Kit 1.0 portrait library.")
    selected = {}
    seen = set()
    with ZipFile(io.BytesIO(blob)) as archive:
        registry = json.loads(archive.read("portrait_registry.json"))
        by_id = {p["id"]: p for p in registry["portraits"]}
        for plate in json.loads(INDEX.read_text(encoding="utf-8")):
            key = f"global_{plate['Number']:03d}"
            record = by_id[key]
            name = key + ".png"
            if (plate["ReleaseAllowed"] is not False or record["fictional"] is not True
                    or record["allowed_regions"] != ["*"] or record["collection"] != "global"
                    or record["path"] != "portraits/global/" + name
                    or (record["width"], record["height"]) != (256, 256)):
                raise ValueError(f"Incorrect review metadata for {key}")
            data = archive.read(record["path"])
            digest = hashlib.sha256(data).hexdigest().upper()
            if digest != plate["Sha256"] or digest in seen:
                raise ValueError(f"Unexpected or duplicate image for {key}")
            seen.add(digest)
            selected[name] = data
    return selected


def install(kit, library):
    library = library.resolve(strict=True)
    client = (REPO / "src/Terrace.Client").resolve()
    if library.is_relative_to(client) or not (library / "interface-v2/index.json").is_file():
        raise ValueError("Supply the external development library containing interface-v2.")
    target = library / "portraits/founders"
    if target.resolve() != target:
        raise ValueError("Refusing to follow a linked portrait folder.")
    images = selections(kit)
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
    args = parser.parse_args()
    install(args.kit, args.library)
