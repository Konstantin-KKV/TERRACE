"""Verify the relocated, internal macOS QA app. Never touches ordinary saves."""
import argparse
import hashlib
import json
import os
import re
import subprocess
import uuid
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / "src/Terrace.Client"
REGISTER = ROOT / "docs/assets/RUNTIME_EXPORT_ALLOWLIST.json"
BINARY = "Contents/MacOS/TERRACE"
RES = "Contents/Resources/"
DATA = RES + "data_Terrace.Client_macos_"
REQUIRED = {BINARY, RES + "TERRACE.pck", "Contents/Info.plist", "Contents/_CodeSignature/CodeResources",
            *(DATA + arch + "/Terrace.Client.dll" for arch in ("arm64", "x86_64"))}


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def inventory(app):
    require(app.is_dir() and not app.is_symlink(), "Invalid app")
    seen, files = set(), {}
    for entry in sorted(app.rglob("*")):
        name = entry.relative_to(app).as_posix()
        require(not entry.is_symlink() and name.casefold() not in seen, "Unexpected link or collision " + name)
        seen.add(name.casefold())
        if entry.is_dir():
            continue
        require(entry.is_file() and entry.stat().st_size, "Invalid file " + name)
        require(name in REQUIRED or name in (RES + "icon.icns", RES + "PrivacyInfo.xcprivacy", "Contents/PkgInfo") or
                name.startswith((DATA + "arm64/", DATA + "x86_64/")), "Unexpected resource " + name)
        if name.startswith(DATA):
            require(entry.suffix in {".dll", ".dylib", ".json"} or entry.name == "createdump",
                    "Unexpected runtime file " + name)
        if entry.suffix == ".json":
            require(entry.name in ("Terrace.Client.runtimeconfig.json", "Terrace.Client.deps.json"),
                    "Unexpected JSON " + name)
        files[name] = digest(entry)
    require(REQUIRED.issubset(files), "Incomplete app")
    return files


def pack_index(log):
    files = {}
    for line in log.splitlines():
        if not line.startswith("EXPORTED PACK "):
            continue
        _, _, sha, url = line.split(" ", 3)
        key = url.removeprefix("res://")
        require(url.startswith("res://") and re.fullmatch("[a-f0-9]{64}", sha) and key and
                key == str(PurePosixPath(key)) and ".." not in PurePosixPath(key).parts and
                "\\" not in key and not key.startswith("/") and key not in files, "Invalid pack record")
        files[key] = sha
    require(files, "Missing pack inventory")
    return files


def play(app, out, locale, with_art, prior=None):
    profile = uuid.uuid4().hex
    env = {key: value for key, value in os.environ.items() if not key.startswith("TERRACE_")}
    env.update(TERRACE_QA_WINDOW="1", TERRACE_CHECK_PROFILE=profile, TERRACE_QA_TRACE_ART="yes")
    if with_art:
        library = Path(os.environ["TERRACE_DEV_LIBRARY"])
        require(library.is_absolute() and (library / "interface-v2/index.json").is_file(), "No review library")
        env["TERRACE_DEV_LIBRARY"] = str(library)
    flags = []
    if not with_art:
        if locale == "ru":
            flags = ["--without-local-kit"]
        else:
            # Exercise the normal empty-catalog branch without touching an
            # installation a tester might have in their own application data.
            missing = out / "empty-catalog"
            missing.mkdir()
            env["TERRACE_DEV_LIBRARY"] = str(missing)
    mode = ("art-" if with_art else "built-in-") + locale
    runs, pack = {}, None
    for stage in ("SAVE", "RELOAD"):
        executable = prior[0] if stage == "SAVE" and prior else app
        args = [str(executable / BINARY), "--windowed", "--resolution", "1280x720", "--audio-driver", "Dummy",
                "--max-fps", "75", "--quit-after", "1200", "--rendering-method", "gl_compatibility",
                "--", "--language=" + locale, *flags]
        filename = mode + "-" + stage
        logfile = out / (filename + ".log")
        with logfile.open("xb") as file:
            subprocess.run(args, cwd=out, env=env, stdout=file, stderr=subprocess.STDOUT, timeout=150, check=True)
        log = logfile.read_text()
        require(f"EXPORTED {stage} PASS" in log and "ERROR:" not in log and "Unhandled exception" not in log,
                "Failed " + filename)
        require(f"EXPORTED LOCALE {locale} kit={with_art}" in log, "Incorrect language or kit")
        if not with_art:
            require("TERRACE QA ART" not in log and "TERRACE local art catalog ready" not in log, "Leaked kit")
        inputs = re.findall(r"^EXPORTED INPUT (.+)$", log, re.M)
        require(inputs == (["enter start-new", "pointer campaign-advance-day", "pointer campaign-save-command"]
                           if stage == "SAVE" else ["enter start-continue"]), "Incorrect controls " + filename)
        found = re.findall(r"^EXPORTED CAMPAIGN 2026-07-02 bytes_sha256=([a-f0-9]{64})$", log, re.M)
        require(len(found) == 1, "Missing gameplay digest")
        if stage == "RELOAD":
            require(env["TERRACE_CHECK_DIGEST"] == found[0], "Changed campaign")
        env["TERRACE_CHECK_DIGEST"] = found[0]
        frames = re.findall(r"^EXPORTED FRAME (.+)$", log, re.M)
        require(len(frames) == 1, "No unique frame")
        path = Path(frames[0])
        require(path.parent.name == "terrace-internal-check-" + profile and path.name ==
                ("created.png" if stage == "SAVE" else "reloaded.png") and not path.is_symlink(),
                "Unexpected frame location")
        frame = out / (filename + ".png")
        with frame.open("xb") as file:
            file.write(path.read_bytes())
        current = pack_index(log)
        if prior and stage == "SAVE":
            require(current == prior[1], "Unexpected writer pack")
        elif prior is None:
            require(pack is None or pack == current, "Pack changed after reload")
        pack = current
        runs[stage] = {"campaign": found[0], "frame": digest(frame), "inputs": inputs}
        print(filename, "PASS", found[0], flush=True)
    return mode, runs, pack


def validate_pack(files, project=PROJECT, register=REGISTER):
    remaining = set(files)
    sources = {}
    scene_ids = set()

    def take(name, sha=None):
        require(name in remaining, "Missing or duplicate " + name)
        require(sha is None or files[name] == sha, "Digest mismatch " + name)
        remaining.remove(name)

    for name in ("project.binary", ".godot/uid_cache.bin", ".godot/global_script_class_cache.cfg"):
        take(name)
    for stub in project.glob("*.cs"):
        take(stub.name, hashlib.sha256(b"\n").hexdigest())
    for item in json.loads(register.read_text())["files"]:
        path = item["path"]
        asset = project / path
        require(not asset.is_symlink() and asset.is_file() and digest(asset) == item["sha256"],
                "Unregistered source " + path)
        require((item["review"], item["release_allowed"]) in (("internal_only", False), ("approved", True)),
                "Unreviewed source " + path)
        if asset.suffix == ".tscn":
            take(path + ".remap")
            pattern = r"\.godot/exported/(\d+)/export-[0-9a-f]{32}-" + re.escape(asset.stem) + r"\.scn"
            candidates = [key for key in remaining if re.fullmatch(pattern, key)]
            require(len(candidates) == 1, "Missing scene " + path)
            key = candidates[0]
            scene_ids.add(key.split("/")[2])
            take(key)
        elif asset.suffix == ".txt":
            key = path
            take(key, item["sha256"])
        else:
            require(asset.suffix in (".ttf", ".jpg", ".svg"), "Unknown importer")
            take(path + ".import")
            mapping = (project / (path + ".import")).read_text()
            keys = re.findall(r'^path="res://(\.godot/imported/[^/"]+)"$', mapping, re.M)
            require(len(keys) == 1, "Unresolved import " + path)
            key = keys[0]
            kind = "fontdata" if asset.suffix == ".ttf" else "ctex"
            require(re.fullmatch(re.escape(asset.name) + r"-[a-f0-9]{32}\." + kind, Path(key).name),
                    "Wrong imported file type " + key)
            take(key, digest(project / key))
        sources[path] = {"source_sha256": item["sha256"], "packed": key, "packed_sha256": files[key],
                         "review": item["review"], "release_allowed": item["release_allowed"]}
    require(len(scene_ids) == 1 and not remaining, "Unrecognized content " + str(sorted(remaining)[:4]))
    return sources


def write_json(path, obj):
    with path.open("x", encoding="utf-8") as file:
        json.dump(obj, file, sort_keys=True, indent=2)
        file.write("\n")


def verify(app):
    subprocess.run(["codesign", "--verify", "--deep", "--strict", str(app)], check=True)
    subprocess.run(["lipo", str(app / BINARY), "-verify_arch", "x86_64", "arm64"], check=True)


# This is the recorded inventory of the previous internal Mac build.
# Only this app can create the isolated historical slot.
HANDOVER_SOURCE = "468734f893fc627d8f2e1b2ddbb00c1ac6718b58"
HANDOVER_FILES = {
    "app.json": "5291496ec1a84eaa5f79c5e4c7094e9d6b655b7d1375dba38ae385ac13d957f4",
    "pack.json": "6a50720ef2b29e135c3ebc46e30bbbc0ad380802b645ff38baab65fc161e9ae6",
    "verified.json": "7a2955d4e1c837ae0545a8f0a6144e4d738360724190c7d2803d4eee7a4363da",
}


def earlier_app(folder):
    for name, pin in HANDOVER_FILES.items():
        path = folder / name
        require(not path.is_symlink() and digest(path) == pin, "Wrong prior manifest " + name)
    record = json.loads((folder / "verified.json").read_text())
    require(record["revision"] == HANDOVER_SOURCE, "Wrong prior revision")
    app = folder / "Clean install/TERRACE.app"
    require(not app.parent.is_symlink() and inventory(app) == json.loads((folder / "app.json").read_text()),
            "Earlier application changed")
    verify(app)
    return app, json.loads((folder / "pack.json").read_text())


def handover(folder, current, out):
    # The old executable starts a new world and saves. The new one continues.
    # No player slot, pre-existing profile or arbitrary save path is accepted.
    old, old_pack = earlier_app(folder)
    source = json.loads((current / "verified.json").read_text())
    require(source["revision"] != HANDOVER_SOURCE, "Need a different reader")
    # The archived pair must also be reproducible after later campaign commits.
    archived = (source["revision"] == "867c9a6c8c32770c37ee4ea1ffbbd8344064dd69" and
                digest(current / "verified.json") == "7a15a3bf34fe8f04ca2904f6738a7889b084bbbe75c13ac24ae3faf471c936bb" and
                digest(current / "app.json") == "e77b908e9a400c10825d95fa9d76a1ef1a68d9062c35d3e5f72a63ffd07db856" and
                digest(current / "pack.json") == "71e50d9efee08b99426d48d4e8e565ee1570239b196788b1c13211b07283b21d")
    require(archived or source["revision"] == subprocess.check_output(
        ["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(), "Use the current verified build")
    app = current / "Clean install/TERRACE.app"
    require(inventory(app) == json.loads((current / "app.json").read_text()), "Current application changed")
    verify(app)
    out.mkdir()
    _, results, pack = play(app, out, "ru", False, prior=(old, old_pack))
    require(pack == json.loads((current / "pack.json").read_text()), "Unexpected reader pack")
    require(inventory(app) == json.loads((current / "app.json").read_text()), "Reader changed")
    earlier_app(folder)
    write_json(out / "handover.json", {"writer": HANDOVER_SOURCE, "reader": source["revision"],
               "hardware": os.uname().machine, "runs": results, "day": "2026-07-02"})
    print("INTERNAL MAC HANDOVER PASS", HANDOVER_SOURCE[:8], source["revision"][:8])


def audit(build, out):
    source = (build / "source.txt").read_text().strip()
    require(source == subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(),
            "Use the export's exact source revision")
    app = build / "TERRACE.app"
    verify(app)
    manifest = inventory(app)
    write_json(out / "app.json", manifest)
    # Exclude export logs, workspace, user profiles and local art. Test the
    # actual archive after moving it to a new directory containing spaces.
    archive = out / ("TERRACE-Internal-mac-" + source[:8] + ".zip")
    subprocess.run(["ditto", "-c", "-k", "--norsrc", "--noextattr", "--keepParent", app, archive], check=True)
    with (out / (archive.name + ".sha256")).open("x") as stream:
        stream.write(f"{digest(archive)}  {archive.name}\n")
    moved = out / "Clean install"
    moved.mkdir()
    subprocess.run(["ditto", "-x", "-k", archive, moved], check=True)
    recovered = moved / app.name
    require(inventory(recovered) == manifest, "Changed files on extraction")
    verify(recovered)
    packs, launches = None, {}
    for language, art in (("ru", False), ("en", False), ("ru", True)):
        name, test, result = play(recovered, out, language, art)
        if packs is None:
            packs = result
            write_json(out / "pack.json", packs)
            write_json(out / "source-assets.json", validate_pack(packs))
        require(result == packs, "Local art changed the pack")
        launches[name] = test
    require(len({record["campaign"] for run in launches.values() for record in run.values()}) == 1,
            "Language or artwork changed the saved world")
    require(inventory(recovered) == manifest, "App changed while running")
    write_json(out / "verified.json", {"revision": source, "hardware": os.uname().machine,
               "archive": archive.name, "archive_sha256": digest(archive), "app_files": len(manifest),
               "pack_count": len(packs), "runs": launches, "audio": "Dummy", "distribution": False})
    print("INTERNAL MAC RESTORE PASS", source[:8], len(manifest), "app files", len(packs), "pack entries")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("build", type=Path)
    cli.add_argument("out", type=Path)
    args = cli.parse_args()
    args.out.mkdir()
    audit(args.build.resolve(), args.out.resolve())
