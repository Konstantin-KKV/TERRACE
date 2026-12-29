"""Audit two sets of native phase9_lab.gd runs, retaining measurements and image digests."""
import argparse
import csv
from hashlib import sha256
from itertools import product
import json
import math
from pathlib import Path
import struct

SIZES = [(1280,720), (1920,1080), (2560,1440)]
BASIC = "01-warning 02-dialog 03-arrival 03-council 04-map 05-ticket 06-empty 07-chart 08-table"
MORE = "09-confirm 10-page 11-single 12-none"
COVERAGE = "proof-inspect long-name warning proof-tools council portrait map-layers map-legend ticket deadline empty chart day ledger"
EXTRA = "title status campaign-main-menu cashbook-spend long-list cashbook-older cashbook-newer search single cashbook-reset"


def verify(root, language, size, percent, after):
    width, height = size
    folder = root / f"{language}-{width}x{height}-{percent}"
    data = (folder/"bounds.json").read_bytes()
    report = json.loads(data)
    def require(condition, label):
        if not condition:
            raise ValueError(f"{folder} {label}")
    require((report["language"], report["width"], report["height"], report["zoom"]) ==
            (language, width, height, percent/100), "profile mismatch")
    log = (folder/"run.log").read_text()
    require("ERROR:" not in log and "GODOT COMPONENT LAB PASS: 17" in log and
            "GODOT NATIVE LAB PASS "+language.upper() in log and log.count("PROOF SIZE ") >= 4
            and all(f"PROOF SIZE ({x}, {y})" in log for x, y in SIZES[:2]), "incomplete run")
    keys = []
    for phase, key, x, y, w, h, vw, vh, full, ok in report["areas"]:
        require(phase and ok and all(map(math.isfinite, (x, y, w, h, vw, vh)))
                and min(w,h,vw,vh)>0 and (full or key=="ticket"), key)
        if full:
            require(abs(w-vw)<=2 and abs(h-vh)<=2, "crop "+key)
        keys.append(key)
    require(keys.count("portrait")>=2 and set((COVERAGE+" "+(EXTRA if after else "")).split())<=set(keys),
            "missing controls")
    shots = (BASIC+" "+(MORE if after else "")).split()
    require(report["captures"] == [s+".png" for s in shots], "wrong capture sequence")
    images = sha256()
    for name in report["captures"]+[f"component-laboratory-{language}.png"]:
        content = (folder/name).read_bytes()
        require(content.startswith(b"\x89PNG\r\n\x1a\n") and struct.unpack(">II",content[16:24])==size, name)
        images.update(sha256(content).digest())
    actions = report["actions"]
    require(min(actions["keyboard"],actions["pointer"])>=7,"missing activation")
    contrast = []
    if after:
        for mode in ("press","leave"):
            score = report["contrast"][mode]
            require(4.5<=score<=21,"contrast "+mode)
            contrast.append(round(score,2))
    else:
        contrast = ["",""]
    return [language,width,height,percent,"after" if after else "before", len(keys),keys.count("ticket"),
            actions["pointer"], actions["keyboard"], *contrast,len(shots)+1,sha256(data).hexdigest(), images.hexdigest()]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before",type=Path)
    parser.add_argument("after",type=Path)
    parser.add_argument("output",type=Path)
    args = parser.parse_args()
    rows = []
    for language, size, percent in product(("ru","en"), SIZES,(100,125)):
        a, b = [verify(path,language,size,percent,after) for after,path in enumerate((args.before,args.after))]
        if a[-1]==b[-1] or b[5]<=a[5] or b[7]<=a[7] or b[8]<=a[8]:
            raise ValueError(f"{language} {size} {percent} missing after coverage")
        rows.extend([a,b])
    with args.output.open("x", newline="") as sink:
        writer=csv.writer(sink,lineterminator="\n")
        writer.writerow("locale width height percent stage areas scroll_papers pointer keys proof_ratio leave_ratio png geometry_sha256 image_sequence_sha256".split())
        writer.writerows(rows)
    print(f"{len(rows)} runs, {sum(r[11] for r in rows)} captures")


if __name__ == "__main__":
    main()
