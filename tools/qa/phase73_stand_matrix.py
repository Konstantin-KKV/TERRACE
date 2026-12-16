"""Cross-check native output against the four simulator-generated ground scenarios."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import re
import struct

JOURNEYS = ["02-important", "03-away", "04-sparse", "05-high"]
SIZES = {(lang, w, h) for lang in ("RU", "EN") for w, h in ((1280, 720), (1920, 1080), (2560, 1440))}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def verify_inputs(directory):
    scenarios = {}
    for key in JOURNEYS:
        oracle = json.loads((directory / f"{key}.expected.json").read_text())
        data = (directory / f"{key}.json").read_bytes()
        digest = sha256(data).hexdigest()
        require(digest.upper() == oracle["sha256"] and oracle["key"] == key, f"Wrong source for {key}")
        require((directory / f"{key}.reload.json").read_bytes() == data, f"Roundtrip mismatch for {key}")
        save = json.loads(data)
        matches = [f for f in save["Fixtures"] if f["Id"].replace("-", "") == oracle["fixture"]]
        require(len(matches) == 1 and matches[0].get("Result") is None
                and matches[0]["Date"] == oracle["date"] > save["CurrentDate"], f"Already played {key}")
        booked = [p for p in save["MatchdayPlans"] if p["FixtureId"] == matches[0]["Id"]
                  and p["OrganizationId"] == save["SelectedOrganizationId"]]
        require(len(booked) == 1 and booked[0]["Outcome"] is None, f"Missing open ticket {key}")
        orders = [c for c in save["Choreographies"] if c["FixtureId"] == matches[0]["Id"]]
        require(len(orders) == (0 if oracle["away"] else 1), f"Incorrect order count for {key}")
        payments = [(booked[0]["TransactionId"],booked[0]["Cost"])]
        for order in orders:
            payments += [(order["TransactionId"],order["Cost"]), (order["Edition"]["Payment"],order["Edition"]["Cost"])]
        for tx, cost in payments:
            records = [t for t in save["Transactions"] if t["Id"] == tx]
            require(len(records) == 1 and records[0]["Amount"] == -cost, f"Missing debit {tx}")
        scenarios[key] = oracle
    require(scenarios["02-important"]["pressure"] != "League" and not scenarios["02-important"]["away"],
            "Expected an important home fixture")
    require(scenarios["03-away"]["away"] and scenarios["03-away"]["omitted"] > 0, "No limited travel")
    require(scenarios["04-sparse"]["density"] <= .30 and scenarios["04-sparse"]["attendees"] <= 3,
            "Expected small visitor party")
    require(scenarios["05-high"]["density"] >= .80 and scenarios["05-high"]["pressure"] == "Title",
            "Expected title pressure")
    return scenarios


def verify_runs(scenarios, directories):
    matrix = set()
    report = {}
    for path in directories:
        log = (path / "run.log").read_text()
        require("GODOT STAND JOURNEYS PASS" in log and "ERROR:" not in log and "Unhandled exception" not in log,
                f"Native failure or incomplete log {path}")
        headers = re.findall(r"^GROUND PASS (\S+) (EN|RU) \((\d+), (\d+)\) pressure=(\w+) attendance=([.\d]+) public=([.\d]+) actions=(\d+)$", log, re.M)
        require(len(headers) == 4 and sorted(row[0] for row in headers) == JOURNEYS, f"Missing journeys {path}")
        signature = {(row[1],int(row[2]),int(row[3])) for row in headers}
        require(len(signature)==1 and not signature & matrix, f"Inconsistent or duplicate launch {path}")
        matrix.update(signature)
        for key, lang, width, height, pressure, attendees, density, steps in headers:
            expected = scenarios[key]
            require(pressure == expected["pressure"] and int(float(attendees)) == expected["attendees"]
                    and abs(float(density)-expected["density"]) < .00001, f"Incorrect context {path}/{key}")
            names = ["01-booked", "02-result", "played-Entrance", "played-Whistle"]
            if not expected["away"]:
                names += ["preview-Entrance", "preview-Display", "played-Display"]
                mask = 255 if key == "05-high" else 60
                require(f"GROUND DISPLAY {key} played- cues={mask} sources=" in log, f"Wrong cues {path}/{key}")
            captures = {}
            for name in names:
                file = path / key / f"{name}.png"
                raw = file.read_bytes()
                require(raw[:8] == b"\x89PNG\r\n\x1a\n" and struct.unpack("!II",raw[16:24])==(int(width),int(height)),
                        f"Unexpected viewport {file}")
                captures[name] = sha256(raw).hexdigest()
            require(len(set(captures.values()))==len(captures), f"Duplicated still in {path}/{key}")
            report[f"{lang}-{width}x{height}/{key}"] = {"actions":int(steps),"frames":captures}
    require(matrix == SIZES, f"Unverified sizes {SIZES-matrix}")
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cases", type=Path)
    parser.add_argument("launches", type=Path, nargs=6)
    parser.add_argument("--json", type=Path)
    args = parser.parse_args()
    report = verify_runs(verify_inputs(args.cases),args.launches)
    if args.json:
        with args.json.open("x") as stream:
            json.dump(report,stream,indent=2,sort_keys=True)
            stream.write("\n")
    print(f"PASS {len(report)} native journeys, {sum(len(s['frames']) for s in report.values())} dimension-checked captures")
