"""Write or verify the exact committed Phase 9 range, excluding unstaged work and private output."""
import argparse
import csv
import io
import re
import subprocess

from phase9_ledger import BASE, DOC, ROOT, require


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, text=True)


def inventory(head):
    require(re.fullmatch(r"[a-f0-9]{40}", head), "Expected a full committed source ID")
    git("merge-base", "--is-ancestor", BASE, head)
    git("merge-base", "--is-ancestor", head, "HEAD")
    span = f"{BASE}..{head}"
    history = git("log", "--reverse", "--topo-order", "--format=%H%x09%s", span).splitlines()
    changes = git("diff", "--name-status", "--no-renames", "-z", span).split("\0")
    require(changes.pop() == "" and len(changes)%2 == 0, "Invalid Git path record")
    files = io.StringIO()
    table = csv.writer(files, lineterminator="\n")
    table.writerow(["source", "change", "path"])
    for status, path in zip(changes[::2], changes[1::2], strict=True):
        require(not path.startswith("Local-TERRACE/"), "Unreviewed private output")
        table.writerow([head,status,path])
    report = ["# Phase 9 · Source history", "", f"Through `{head}`", "",
              f"Base `{BASE}`. {len(history)} commits and {len(changes)//2} paths with a net change. "
              "[Files](PHASE_9_FILES.csv) · [Evidence and current state](PHASE_9_STATE.md) · "
              "[Restore points](PHASE_9_RECOVERY_POINTS.md).", "",
              "Snapshot of committed source through the printed revision. The index commit itself and "
              "any subsequent work are outside this range. Check git log for later changes. "
              "Commit existence alone does not establish verification or publication.", "",
              "| Commit | Subject |", "|---|---|"]
    for row in history:
        commit, title = row.split("\t", 1)
        report.append("| `" + commit + "` | " + title.replace("|", r"\|") + " |")
    return "\n".join(report) + "\n", files.getvalue()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="refresh through local HEAD")
    args = parser.parse_args()
    report,files = DOC/"PHASE_9_CHECKPOINTS.md", DOC/"PHASE_9_FILES.csv"
    if args.write:
        head = git("rev-parse","HEAD").strip()
    else:
        match = re.search(r"^Through `([a-f0-9]{40})`$",report.read_text(encoding="utf-8"),re.M)
        require(match, "Missing snapshot target")
        head = match[1]
    for path, text in zip((report,files), inventory(head), strict=True):
        if args.write:
            path.write_text(text, encoding="utf-8", newline="")
        else:
            require(path.read_text(encoding="utf-8") == text, f"Snapshot differs at {path.name}")
    print("Index", head, "later commits", git("rev-list","--count",head+"..HEAD").strip())


if __name__ == "__main__":
    main()
