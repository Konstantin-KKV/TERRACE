"""Build isolated Phase 9 examples only from the pinned test suite."""
import argparse
import hashlib
import json
import os
import re
import subprocess
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
FILTER = "|".join("FullyQualifiedName~" + term for term in (
    "Travel_bed_reads", "Lining_another_visit", "SeniorChair_keeps_actual", "ClubMaterials_repay",
    "StandChorusTests", "SingleSunday_preserves", "SingleSunday_covers", "Admission_dossier_warns",
    "RegionalWeeks_personal"))
CASES = {
    "p9-01": ("unpaid", "2026-07-10", 16, False),
    "p9-02": ("second-sunday", "2026-07-19", 317, True),
    "p9-03": ("first-day", "2028-08-07", 33, True),
    "p9-04": ("mandate", "2026-07-01", 16, False),
    "p9-05": ("cloth", "2026-07-10", 16, False),
    "p9-06": ("one-road", "2026-08-07", 46, True),
    "p9-07": ("one-care", "2026-10-01", 39, True),
    "p9-08": ("member-signed", "2026-07-01", 16, False),
    "p9-09": ("quiet-101", "2026-12-24", 51, True),
    "p9-10": ("quiet-201", "2026-12-24", 51, True),
    "p9-11": ("quiet-301", "2026-12-24", 120, True),
    "p9-12": ("quiet-1521", "2026-12-24", 149, True),
}


def pins():
    entries = re.findall(r'"(p9-[0-9]{2})" => "([a-f0-9]{64})",', (HERE / "InternalExportCheck.cs").read_text())
    if len(entries) != len(CASES) or dict(entries).keys() != CASES.keys():
        raise ValueError("Check internal case registration")
    return dict(entries)


def collect(generated):
    if generated.is_symlink() or not generated.is_dir():
        raise ValueError("Expected the test output folder")
    fixtures, hashes = {}, pins()
    for case, (name, day, version, personal) in CASES.items():
        path = generated / (name + ".json")
        if path.is_symlink() or not path.is_file() or path.stat().st_nlink != 1:
            raise ValueError("Missing or linked example " + case)
        data = path.read_bytes()
        if hashlib.sha256(data).hexdigest() != hashes[case]:
            raise ValueError("Changed example " + case)
        state = json.loads(data)
        mode = (state.get("PersonalCareer") or {}).get("IsPersonalMode", False)
        if (state["CurrentDate"], state["FormatVersion"], mode) != (day, version, personal):
            raise ValueError("Wrong campaign " + case)
        fixtures[case + ".json"] = data
    return fixtures


def generate(folder):
    folder.mkdir()
    env = {k: v for k, v in os.environ.items() if not k.startswith("TERRACE_")}
    env.update(TERRACE_QA_VOICE_OUT=str(folder), TERRACE_QA_CHORUS_OUT=str(folder),
               TERRACE_QA_PRIORITIES_OUT=str(folder))
    log = folder / "tests.log"
    with log.open("xb") as stream:
        subprocess.run(["dotnet", "test", "tests/Terrace.Persistence.Tests", "--no-restore", "--filter", FILTER],
                       cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=360)
    if not re.search(r"Failed:\s+0, Passed:\s+22, Skipped:\s+0,", log.read_text()):
        raise ValueError("Expected the full set of 22 fixture cases")
    return collect(folder)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("fresh", type=Path)
    print("Verified", len(generate(cli.parse_args().fresh.resolve())), "private examples")
