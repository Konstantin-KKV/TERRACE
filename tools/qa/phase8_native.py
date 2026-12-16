"""Run native Phase 8 scenarios in fresh directories. Require each route's own final result."""
import argparse
import csv
import hashlib
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
CLIENT = ROOT / "src" / "Terrace.Client"
# Variant, observer, final Godot log prefix, additional user switches.
CASES = {
    "stencils": ("stencils", "STENCILS", []),
    "relations": ("study", "STUDY", ["--damage"]),
    "career": ("study_career", "CAREER STUDY", []),
    "admit": ("study_career", "CAREER STUDY", ["--join"]),
    "decline": ("study_career", "CAREER STUDY", ["--join", "--lapse"]),
    "withdraw": ("study_career", "CAREER STUDY", ["--join", "--withdraw"]),
    "council": ("study_council", "PHASE8 STUDY", ["--abandon"]),
    "lapse": ("study_council", "PHASE8 STUDY", ["--lapse", "--keyboard"]),
    "match": ("study_match", "MATCH PRACTICE", ["--manual-archive"]),
    "still": ("study_match", "MATCH PRACTICE", ["--reduced"]),
    "alias": ("signature", "PHASE8 PRESS", []),
    "voice": ("self", "SELF", []),
    "reply": ("official", "PHASE8 OFFICIAL PRESS", []),
    "cup": ("sport", "COURT", []),
    "coach": ("court_roles", "COURT ROLES", []),
    "guide": ("handbook", "HANDBOOK", []),
    "pair": ("second_sector", "TWO SECTORS", []),
    "omit": ("second_sector", "TWO SECTORS WITHDRAWAL", ["--withdraw"]),
    "peer": ("peer", "BALANCE", ["--capacity"]),
    "regional": ("regional_review", "REGIONAL", ["--capacity"]),
    "hearing": ("access", "ACCESS", []),
    "wishlist": ("ticket_gift", "MUSEUM WISHLIST", ["--wishlist"]),
    "artist": ("design_commissions", "ART CAREER", []),
    "passbrief": ("design_commissions", "ART DECLINE", ["--decline"]),
    "overdue": ("design_commissions", "ART LATE", ["--late"]),
    "witness": ("archive_return", "ARCHIVE RETURN", []),
    "private": ("archive_return", "ARCHIVE RETURN", ["--pass","--keyboard"]),
    "coop": ("publication", "INDEPENDENT PRINT", ["--co-op","--keyboard"]),
    "express": ("publication", "INDEPENDENT PRINT", ["--express"]),
    "bulk": ("publication", "INDEPENDENT PRINT", ["--co-op","--overstock","--keyboard"]),
    "casefile": ("ticket_gift", "HQ CASE", ["--hq-case"]),
    "gift": ("ticket_gift", "TICKET GIFT", []),
    "sold": ("ticket_charity", "TICKET CHARITY", []),
    "reserve": ("ticket_charity", "TICKET CHARITY", ["--high"]),
    "patch": ("workshop_goods", "LOCAL GOODS", []),
    "jacket": ("workshop_goods", "LOCAL JACKET", ["--jacket"]),
    "postcard": ("workshop_goods", "LOCAL POSTCARD", ["--postcard"]),
    "projects": ("workshop_projects", "PROJECTS", []),
    "pressrun": ("publication", "INDEPENDENT PRINT", []),
    "overstock": ("publication", "INDEPENDENT PRINT", ["--overstock","--keyboard"]),
    "initials": ("circuit_portraits", "CIRCUIT ART", ["--without-local-kit"]),
    "portrait": ("circuit_portraits", "PORTRAIT CHOICE", ["--portrait-choice"]),
}
SIZES = {"ru": (1280,720), "en": (1920,1080)}
ERROR = re.compile(r"ERROR:|Unhandled exception|ObjectDB instances leaked|FATAL:|SCRIPT ERROR")


def digest(file):
    with file.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest() if hasattr(hashlib, "file_digest") else hashlib.sha256(stream.read()).hexdigest()


def verdict(code, text, case, lang, size, captures):
    marker = "GODOT " + CASES[case][1] + " PASS "
    if code or ERROR.search(text):
        return "engine failure"
    completed = [line for line in text.splitlines() if line.startswith(marker)]
    if not completed:
        return "missing final result"
    if not any(re.search(r"\b"+lang.upper()+r"\b",line) for line in completed):
        return "wrong language"
    if case == "peer" and "GODOT PHASE8 PEER PASS " not in text:
        return "incorrect peer path"
    if case in ("regional","witness","private") and "GODOT BALANCE PASS " + lang.upper() not in text:
        return "missing source integrity check"
    if case in ("sold","reserve"):
        expected = "funded" if case == "sold" else "unsold"
        if not any(line.rstrip().endswith(" "+expected) for line in completed):
            return "wrong auction outcome"
    if case == "initials" and not any("0 illustrations" in line and "7 initials" in line for line in completed):
        return "wrong fallback art"
    endings = {"artist":"work=3h artist=12 contributor=4 displays=1", "passbrief":"paid=0", "overdue":"release=16",
               "witness":"sign=true", "private":"sign=false", "wishlist":"request, gift, expiry, reload, archive"}
    if case in endings and not any(line.rstrip().endswith(" "+endings[case]) for line in completed):
        return "incorrect career outcome"
    printers = {"coop": (6,2,16,18), "bulk": (3,37,32,10), "express": (8,0,18.3,24)}
    if case in printers:
        name = ("Express" if lang=="en" else "Срочная печать") if case=="express" else (
            "Print co-op" if lang=="en" else "Кооператив")
        pattern = (r" · supplier "+re.escape(name)+r" · sold (\d+) · recycled ([\d.]+) · expense ([\d.]+)"
                   r" · revenue ([\d.]+) · transfers 2$")
        if not any(tuple(map(float,m.groups())) == printers[case] for line in completed
                   if (m := re.search(pattern,line)) and all(v.count(".")<=1 and v!="." for v in m.groups())):
            return "incorrect printer receipt"
    if case in ("pressrun","overstock"):
        totals = [m.groups() for line in completed
                  if (m := re.search(r"\bsold (\d+)(?:\.0+)? .*recycled (\d+)(?:\.0+)? ",line))]
        if not any((int(sold),int(left)) == ((8,0) if case == "pressrun" else (3,37)) for sold,left in totals):
            return "wrong print outcome"
    if case == "relations" and not any(p.name == "06-corrupt.png" for p in captures):
        return "missing broken save check"
    if case == "alias" and not any(p.name == "02b-private.png" for p in captures):
        return "missing privacy check"
    if not captures:
        return "missing native evidence"
    for image in captures:
        with image.open("rb") as stream:
            header = stream.read(24)
            if len(header) != 24 or not header.startswith(b"\x89PNG\r\n\x1a\n") or struct.unpack(">II", header[16:]) != size:
                return "wrong viewport " + image.name
            stream.seek(-8, 2)
            if stream.read(4) != b"IEND":
                return "incomplete capture"
    return "pass"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", default=os.environ.get("GODOT_BIN") or shutil.which("godot"))
    parser.add_argument("--language", choices=["ru","en","both"], default="both")
    parser.add_argument("--peer-slot", type=Path, help="Synthetic output of Terrace.CityStudy --peer-slot")
    parser.add_argument("--witness-slot", type=Path, help="Synthetic historian-witness.json from TeachingProbe")
    parser.add_argument("--regional-slot", type=Path, help="Synthetic output of Terrace.CityStudy --regional-slot")
    parser.add_argument("--only", nargs="+", choices=list(CASES))
    parser.add_argument("--timeout", type=int, default=240, help="Wall time limit per route in seconds")
    args = parser.parse_args()
    if not args.godot or args.timeout < 1:
        parser.error("Supply Godot .NET with --godot and a positive timeout.")
    slots = {"peer":args.peer_slot,"regional":args.regional_slot,"witness":args.witness_slot,"private":args.witness_slot}
    selected = args.only or [k for k in CASES if k not in slots or slots[k]]
    for key, file in slots.items():
        if key in selected and not file:
            flag = "witness" if key == "private" else key
            parser.error(f"{key} requires --{flag}-slot with its prepared synthetic input.")
        if not args.only and not file:
            print(f"{key} excluded. Supply --{key}-slot to include this route.")
    base = ROOT / "Local-TERRACE" / "p8" / "native"
    base.mkdir(exist_ok=True,parents=True)
    out = Path(tempfile.mkdtemp(dir=base,prefix="run-"))
    print(out,flush=True)
    code = subprocess.check_output(["git","rev-parse","HEAD"],cwd=ROOT,text=True).strip()
    dirty = bool(subprocess.check_output(["git","status","--porcelain"],cwd=ROOT))
    (out/"source.txt").write_text(code + (" with local changes" if dirty else "")+"\n")
    failures = 0
    with (out/"results.csv").open("w",newline="",encoding="utf-8") as stream:
        results = csv.writer(stream)
        results.writerow(["case","language","window","exit","result","images","log_sha256"])
        for lang,size in SIZES.items():
            if args.language not in ("both",lang):
                continue
            resolution = "%dx%d"%size
            for case in dict.fromkeys(selected):
                script,_,switches = CASES[case]
                folder = out / (case+"-"+lang)
                folder.mkdir()
                log = folder / "run.log"
                env = dict(os.environ,TERRACE_CAPTURE_DIR=str(folder),TERRACE_QA_DRAIN_MANAGED_SCENES="1")
                if case in slots:
                    env["TERRACE_QA_CAREER_SLOT"] = str(slots[case].resolve(strict=True))
                cmd = [args.godot,"--path",str(CLIENT),"--windowed","--max-fps","75","--resolution",resolution,
                       "--rendering-method","gl_compatibility","--audio-driver","Dummy","--quit-after","4600",
                       "--script",str(ROOT/"tools"/"qa"/("phase8_"+script+"_route.gd")),
                       "--","--language="+lang,"--window-size="+resolution,"--qa-draw",*switches]
                with log.open("wb") as handle:
                    try:
                        status = subprocess.run(cmd,cwd=ROOT,env=env,stdout=handle,stderr=subprocess.STDOUT,
                                                timeout=args.timeout,check=False).returncode
                    except subprocess.TimeoutExpired:
                        status = 124
                captures = list(folder.glob("*.png"))
                result = verdict(status,log.read_text(errors="replace"),case,lang,size,captures)
                results.writerow([case,lang,resolution,status,result,len(captures),digest(log)])
                stream.flush()
                failures += result!="pass"
                print(case,lang,result,len(captures),flush=True)
    return int(failures!=0)


if __name__=="__main__":
    sys.exit(main())
