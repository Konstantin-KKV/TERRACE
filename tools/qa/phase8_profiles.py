"""Exercise the native presentation controls and two live game modes in isolation."""
import argparse
import csv
import hashlib
import itertools
from pathlib import Path
import os
import shutil
import struct
import subprocess
import tempfile

from phase8_membership import clean_environment

ROOT = Path(__file__).resolve().parents[2]
SIZES = ("1280x720", "1920x1080", "2560x1440")
PROOFS = {
    "career": (("career-route-title", *(f"opening-hours-{i}" for i in range(7)), "career-candidate",
                "opening-goal", "opening-languages", "opening-pay", "opening-household",
                "application-start", "story-start-route"), ("00-menu","01-route","02-proof")),
    "admission": (("nations-authority","stand-view-phase","stand-camera-actions","nations-table"),
                  ("01-notice","02-entry")),
    "archive": (("atlas-registration","archive-selected-detail"), ("02-facts","03-record")),
}
OPENINGS = (("casual","Nikita Lebedev"), ("artist","Yuri Gromov"), ("organizer","Pavel Morozov"))


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def validate(folder, status, case, lang, size, scale, keys):
    width, height = map(int,size.split("x"))
    window = f"({width}, {height})"
    text = (folder/"run.log").read_text(errors="replace")
    profile = f"GODOT PROFILE {window} {lang.upper()} scale={scale} reduced=1 input={'keys' if keys else 'pointer'}"
    if case == "career":
        _, name = OPENINGS[SIZES.index(size)]
        done = f"GODOT ROLE PASS {window} {lang.upper()} {name} contacts "
    else:
        date = "2031-12-30" if case == "archive" else "2026-10-02"
        done = f"GODOT BALANCE PASS {lang.upper()} {date} {window}"
    if status or "ERROR:" in text or "Unhandled exception" in text or text.splitlines().count(profile)!=1:
        return "runtime or profile"
    if sum(line.startswith(done) for line in text.splitlines()) != 1:
        return "missing outcome"
    controls, frames = PROOFS[case]
    if [line[14:] for line in text.splitlines() if line.startswith("GODOT VISIBLE ")] != list(controls):
        return "incomplete visibility checks"
    pictures = list(folder.glob("*.png"))
    if set(p.stem for p in pictures) != set(frames) or len({sha(p) for p in pictures}) != len(frames):
        return "missing or repeated frame"
    for picture in pictures:
        header = picture.read_bytes()[:24]
        if (len(header)!=24 or header[:8]!=b"\x89PNG\r\n\x1a\n" or
                struct.unpack(">II",header[16:])!=(width,height)):
            return "invalid capture size"
    return "pass"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot",default=os.environ.get("GODOT_BIN") or shutil.which("godot"))
    parser.add_argument("--out",type=Path,required=True,help="Existing parent for an isolated evidence directory")
    parser.add_argument("--no-build",action="store_true",help="Use binaries from the current revision")
    parser.add_argument("--only",nargs="+",choices=list(PROOFS))
    parser.add_argument("--size",choices=SIZES)
    args = parser.parse_args()
    if not args.godot or not args.out.is_dir():
        parser.error("Provide Godot .NET and an available evidence directory.")
    out = Path(tempfile.mkdtemp(prefix="profiles-",dir=args.out.resolve()))
    print(out,flush=True)
    env = clean_environment()
    seeds = out/"synthetic"
    seeds.mkdir()
    with (out/"prepare.log").open("xb") as log:
        if not args.no_build:
            subprocess.run(["dotnet","build","Terrace.sln","--no-restore"],cwd=ROOT,env=env,stdout=log,
                           stderr=subprocess.STDOUT,check=True)
        subprocess.run(["dotnet","test","tests/Terrace.Persistence.Tests","--no-build","--filter",
                        "FullyQualifiedName~NorhavenRegister_gazette"],cwd=ROOT,
                       env=dict(env,TERRACE_QA_VOICE_OUT=str(seeds)),stdout=log,stderr=subprocess.STDOUT,check=True)
    slots = {"admission":seeds/"register-open.json","archive":seeds/"register-past.json"}
    hashes = {p:sha(p) for p in slots.values()}
    cases = itertools.product((args.size,) if args.size else SIZES, (125,100), ("ru","en"),
                              dict.fromkeys(args.only or PROOFS))
    failures = 0
    with (out/"checks.csv").open("x",newline="") as stream:
        writer=csv.writer(stream)
        writer.writerow(["case","language","window","scale","input","result","path","sha256"])
        for size,scale,lang,case in cases:
            keys = (scale == 125) != (case == "career")
            role = OPENINGS[SIZES.index(size)][0]
            leaf = f"{case}-{size}-{scale}-{lang}"
            folder = out/leaf
            folder.mkdir()
            route = "phase8_supporter_start" if case=="career" else "phase8_norhaven_register"
            switches = ["--direct","--"+role] if case=="career" else ["--capacity"]
            if keys:
                switches.append("--keyboard")
            if scale==125:
                switches.append("--large-ui")
            run_env = dict(env,TERRACE_CAPTURE_DIR=str(folder),TERRACE_QA_DRAIN_MANAGED_SCENES="1")
            if case in slots:
                run_env["TERRACE_QA_CAREER_SLOT"]=str(slots[case])
            command = [args.godot,"--path","src/Terrace.Client","--windowed","--max-fps","75","--resolution",size,
                       "--rendering-method","gl_compatibility","--audio-driver","Dummy","--quit-after","14000",
                       "--script",str(ROOT/"tools/qa"/(route+".gd")),"--","--language="+lang,
                       "--window-size="+size,"--qa-draw","--access-profile",*switches]
            with (folder/"run.log").open("xb") as log:
                try:
                    code = subprocess.run(command,cwd=ROOT,env=run_env,stdout=log,stderr=subprocess.STDOUT,
                                          timeout=240,check=False).returncode
                except subprocess.TimeoutExpired:
                    code = 124
            result = validate(folder,code,case,lang,size,scale,keys)
            if any(sha(p)!=digest for p,digest in hashes.items()):
                raise RuntimeError("The route wrote to a source fixture.")
            failures += int(result!="pass")
            for path in [folder/"run.log", *sorted(folder.glob("*.png"))]:
                writer.writerow([case,lang,size,scale,"keys" if keys else "pointer",result,
                                 str(path.relative_to(out)),sha(path)])
            stream.flush()
            print(leaf,result,flush=True)
    return int(failures!=0)


if __name__=="__main__":
    raise SystemExit(main())
