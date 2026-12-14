"""Compare a Windows QA folder to a trusted manifest kept outside the build."""
import argparse
import hashlib
import json
from pathlib import Path


RUNTIME = "data_Terrace.Client_windows_x86_64"
REQUIRED = {"TERRACE.exe", "TERRACE.pck", RUNTIME + "/Terrace.Client.dll",
            RUNTIME + "/coreclr.dll", RUNTIME + "/hostfxr.dll"}


def inventory(root):
    root = Path(root)
    if not root.is_dir() or root.is_symlink():
        raise ValueError("Expected a Windows QA directory")
    files = {}
    seen = set()
    for path in sorted(root.rglob("*")):
        key = path.relative_to(root).as_posix()
        if path.is_symlink() or getattr(path, "is_junction", lambda: False)():
            raise ValueError(f"Unexpected link {key}")
        if key.casefold() in seen:
            raise ValueError(f"Case collision {key}")
        seen.add(key.casefold())
        if path.is_dir():
            continue
        if not path.is_file() or (key not in REQUIRED and not key.startswith(RUNTIME + "/")):
            raise ValueError(f"Unexpected export entry {key}")
        digest = hashlib.sha256()
        with path.open("rb") as stream:
            for block in iter(lambda: stream.read(1024 * 1024), b""):
                digest.update(block)
        if key in REQUIRED and not path.stat().st_size:
            raise ValueError(f"Empty export entry {key}")
        files[key] = digest.hexdigest()
    if REQUIRED - files.keys():
        raise ValueError("Incomplete export " + ", ".join(sorted(REQUIRED - files.keys())))
    return files


def check(root, manifest, create=False):
    root, manifest = Path(root), Path(manifest)
    if root.resolve() in manifest.resolve().parents:
        raise ValueError("Keep the trusted manifest outside the export directory")
    files = inventory(root)
    if create:
        with manifest.open("x", encoding="utf-8") as stream:
            json.dump(files, stream, sort_keys=True, indent=2)
            stream.write("\n")
    expected = json.loads(manifest.read_text(encoding="utf-8"))
    if not isinstance(expected, dict) or not expected:
        raise ValueError("Invalid trusted manifest")
    changed = sorted(key for key in files.keys() | expected.keys() if files.get(key) != expected.get(key))
    if changed:
        raise ValueError("Export mismatch " + ", ".join(changed))
    return len(files)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--create", action="store_true", help="Only for the original, inspected export")
    args = parser.parse_args()
    try:
        count = check(args.folder, args.manifest, args.create)
    except (ValueError, OSError) as exc:
        parser.exit(1, f"{exc}\n")
    print(f"Windows QA {'inventory' if args.create else 'verification'} passed for {count} files")
