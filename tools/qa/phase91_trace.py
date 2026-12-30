"""Reconcile 146 inherited reviews to evidence. Never promote acceptance from a test name."""
import argparse
from collections import Counter, defaultdict
import csv
from hashlib import sha256
from pathlib import Path
import re
import subprocess
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parents[2]


def records(name):
    with (ROOT / "docs" / name).open(encoding="utf-8", newline="") as src:
        items = list(csv.DictReader(src))
    if len(set(r["id"] for r in items)) != len(items):
        raise ValueError(f"Duplicate inherited ID in {name}")
    return {r["id"]: r for r in items}


def sources():
    found = defaultdict(list)
    for path in sorted((ROOT / "tests").glob("*.Tests/*.cs")):
        short = path.stem.removeprefix("PersonalCareerPersistenceTests.").removesuffix("Tests")
        found[short].append(path)
    return found


def test_names(path):
    code = path.read_text(encoding="utf-8")
    namespace = re.search(r"\bnamespace\s+([.\w]+)", code)[1]
    classes = list(re.finditer(r"\bclass\s+(\w+Tests)\b", code))
    names = set()
    for i, current in enumerate(classes):
        end = classes[i + 1].start() if i + 1 < len(classes) else len(code)
        methods = re.findall(
            r"\[(?:Theory|Fact)\b[^]]*\]\s*(?:\[[^\n]*\]\s*|//[^\n]*\n\s*)*"
            r"public\s+(?:async\s+)?(?:void|Task)\s+(\w+)\s*\(", code[current.end():end])
        names.update(namespace + "." + current[1] + "." + v for v in methods)
    return names


def passed_tests(folder):
    passed = Counter()
    assemblies = Counter()
    for path in sorted(folder.glob("*.trx")):
        doc = ElementTree.parse(path)
        definitions = {}
        for case in doc.findall(".//{*}TestDefinitions/{*}UnitTest"):
            method = case.find("{*}TestMethod")
            identity = case.get("id")
            if not identity or identity in definitions or method is None:
                raise ValueError("Invalid or repeated test definition")
            definitions[identity] = method.get("className") + "." + method.get("name")
        results = doc.findall(".//{*}Results/{*}UnitTestResult")
        if not results or doc.find(".//{*}Counters").get("total") != str(len(results)):
            raise ValueError("Missing or incomplete result rows")
        ids = {r.get("testId") for r in results}
        if len(ids) != len(results) or ids != set(definitions):
            raise ValueError("Expected one result per test definition")
        modules = {name.split(".Tests.")[0] for name in definitions.values()}
        if len(modules) != 1 or modules.intersection(assemblies):
            raise ValueError("Use a single fresh TRX for each test project")
        for r in results:
            if r.get("outcome") != "Passed":
                raise ValueError("Unsuccessful or skipped case")
            key = definitions[r.get("testId")]
            passed[key] += 1
            assemblies[key.split(".Tests.")[0]] += 1
    if set(assemblies) != {"Terrace.Persistence", "Terrace.Simulation"}:
        raise ValueError("Need the complete suite from both test projects")
    return passed, assemblies


def reconcile(traces, results=None):
    original = records("production/PHASE_9_ACCEPTANCE.csv")
    matrix = records("qa/PHASE_9_1_CROSSWALK.csv")
    active = records("production/PHASE_9_1_TRACKER.csv")
    if len(matrix) != 146 or set(matrix) != {k for k in original if original[k]["status"] == "Implemented-Unverified"}:
        raise ValueError("Original population changed")
    source = sources()
    distinct = set()
    for key, row in matrix.items():
        spec = original[key]
        evidence = ROOT / spec["evidence"]
        if not evidence.is_file() or not row["review_ru"] or spec["source_clause"] != active[key]["criterion"]:
            raise ValueError("Missing original evidence or clause " + key)
        for tag in row["local_traces"].split():
            if tag != "-" and not (traces / tag).is_dir():
                raise ValueError("Missing local trace " + tag)
        tests, paths = set(), []
        for short in row["test_sources"].split():
            if short == "-":
                continue
            if len(source[short]) != 1:
                raise ValueError("Ambiguous test class " + short)
            file = source[short][0]
            names = test_names(file)
            if not names:
                raise ValueError("No attributed test names in " + short)
            paths.append(file.relative_to(ROOT).as_posix())
            tests.update(names)
        if results is not None:
            missing = tests.difference(results)
            if missing:
                raise ValueError("Missing test results " + str(sorted(missing)))
        distinct.update(tests)
        yield [key, spec["source_clause"], spec["evidence"], sha256(evidence.read_bytes()).hexdigest(),
               " ".join(paths), row["local_traces"], row["review_ru"], len(tests),
               sum(results[n] for n in tests) if results is not None and tests else "",
               " ".join(sorted(tests))]
    print(len(matrix), "inherited requirements,", len(distinct), "distinct associated test methods")


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("traces", type=Path)
    cli.add_argument("--checkpoint", type=Path, help="Local clean recovery containing tree and results")
    cli.add_argument("--output", type=Path)
    args = cli.parse_args()
    passed = None
    if args.checkpoint:
        restored = args.checkpoint / "tree"
        rev = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=restored, text=True).strip()
        if not rev.startswith(args.checkpoint.name):
            raise ValueError("Unexpected checkpoint tree")
        for root in (restored, ROOT):
            subprocess.run(["git", "diff", "--quiet", rev, "--", "tests", "src"], cwd=root, check=True)
        passed, assemblies = passed_tests(args.checkpoint / "results")
        print(rev, dict(assemblies))
    rows = list(reconcile(args.traces, passed))
    if args.output:
        if passed is None:
            raise ValueError("Cannot write an evidence audit without actual results")
        with args.output.open("x", encoding="utf-8", newline="") as dst:
            writer = csv.writer(dst, lineterminator="\n")
            writer.writerow("id source_clause prior_evidence prior_sha256 test_files local_traces review_ru methods cases_passed test_names revision".split())
            writer.writerows(r + [rev] for r in rows)


if __name__ == "__main__":
    main()
