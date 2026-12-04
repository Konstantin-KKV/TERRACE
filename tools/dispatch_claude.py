#!/usr/bin/env python3
"""Dispatch a scoped TERRACE task to the existing Claude Code subscription."""

import argparse
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
from uuid import UUID


ROOT = Path(__file__).resolve().parents[1]


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("task", help="Task identifier, such as A-001")
    parser.add_argument("brief", type=Path, help="Local English brief to send")
    parser.add_argument("--model", default="opus")
    parser.add_argument("--effort", choices=("low", "medium", "high", "xhigh", "max"),
                        help="Set reasoning effort for this Claude Code session")
    parser.add_argument("--resume", type=UUID)
    parser.add_argument("--timeout", type=int, default=900, help="Maximum seconds")
    parser.add_argument("--allow-file", action="append", default=[], metavar="REPO_PATH",
                        help="Allow Edit and Write for one existing or new repository file")
    args = parser.parse_args()
    if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_-]*", args.task) or args.timeout < 1:
        parser.error("Use a task ID containing letters, digits, hyphens or underscores and a positive timeout.")
    allowed_paths = []
    for value in args.allow_file:
        path = (ROOT / value).resolve()
        if not path.is_relative_to(ROOT) or ".git" in path.relative_to(ROOT).parts or not path.suffix:
            parser.error("--allow-file requires a specific working-tree file under TERRACE.")
        allowed_paths.append(path.relative_to(ROOT).as_posix())
    log_dir = Path(tempfile.mkdtemp(prefix=f"terrace-{args.task}-"))
    command = [
        "claude", "--print", "--output-format", "stream-json", "--verbose", "--model", args.model,
        "--restricted", "--strict-mcp-config", "--mcp-config", '{"mcpServers":{}}',
        "--permission-mode", "default", "--permission-prompts", "none",
        "--tools", "Read,Glob,Grep,Edit,Write" if allowed_paths else "Read,Glob,Grep",
    ]
    if allowed_paths:
        command.extend(["--allowedTools", "Read", "Glob", "Grep"])
        command.extend(f"{tool}({path})" for path in allowed_paths for tool in ("Edit", "Write"))
    if args.effort:
        command.extend(["--effort", args.effort])
    if args.resume:
        command.extend(["--resume", str(args.resume)])
    print(f"{args.task} logs: {log_dir}", flush=True)
    stream = log_dir / "claude.ndjson"
    try:
        with args.brief.open("rb") as prompt, stream.open("wb") as output, (log_dir / "stderr.txt").open("wb") as error:
            status = subprocess.run(command, cwd=ROOT, stdin=prompt, stdout=output, stderr=error,
                                    timeout=args.timeout, check=False).returncode
    except subprocess.TimeoutExpired:
        status = 124
    except OSError as error:
        print(error, file=sys.stderr)
        status = 1

    session = outcome = None
    if stream.exists():
        for line in stream.read_text(encoding="utf-8").splitlines():
            try:
                event = json.loads(line)
            except json.JSONDecodeError:
                continue
            session = event.get("session_id", session)
            if event.get("type") == "result":
                outcome = event.get("subtype")
                if event.get("is_error"):
                    outcome = "error"
                    result = event.get("result") or ""
                    if isinstance(result, str) and result.lower().startswith("you've hit your ") and "limit" in result.lower():
                        outcome = "usage_limit"
                    if status == 0:
                        status = 1
    if status == 0 and outcome != "success":
        status = 1
    summary = {"task": args.task, "session_id": session, "outcome": outcome, "exit_status": status}
    (log_dir / "run.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(summary))
    return status


if __name__ == "__main__":
    sys.exit(main())
