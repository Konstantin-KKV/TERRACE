"""Generate isolated 1/5/10/25/50-year campaign saves with the selected harness."""
import argparse
import concurrent.futures
import subprocess
import time
from pathlib import Path

PERSONAL = ("passive", "council", "household")
GROUP = ("neglect", "rebuild", "expansion", "creative", "travelclub", "conservative", "community")
SEEDS = (2026, 99)
YEARS = (1, 5, 10, 25, 50)


def run(harness, out, seed, policy, personal=PERSONAL):
    folder = out / f"seed{seed}"
    folder.mkdir(exist_ok=True, parents=True)
    target = folder / policy
    args = ["--career-horizon", "50"] if policy in personal else ["--group-horizon"]
    start = time.monotonic()
    with (folder / (policy + ".log")).open("x") as log:
        proc = subprocess.run(["dotnet", str(harness), *args, str(seed), str(target), policy],
                              stdout=log, stderr=subprocess.STDOUT, timeout=600)
    elapsed = time.monotonic() - start
    (folder / (policy + ".seconds")).write_text(f"{elapsed:.3f}\n")
    print(seed, policy, proc.returncode, round(elapsed, 2), flush=True)
    return proc.returncode == 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("harness", type=Path)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--jobs", type=int, default=3)
    parser.add_argument("--policies", nargs="+", choices=PERSONAL + GROUP, default=GROUP + PERSONAL)
    args = parser.parse_args()
    pairs = [(seed, role) for role in args.policies for seed in SEEDS]
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.jobs) as executor:
        results = list(executor.map(lambda pair: run(args.harness, args.folder, *pair), pairs))
    raise SystemExit(0 if all(results) else 1)
