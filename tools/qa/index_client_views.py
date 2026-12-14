"""List native view builders, navigation controls, modals and named controls for screen review."""
import csv
from pathlib import Path
import re
import sys

CLIENT = Path(__file__).resolve().parents[2] / "src/Terrace.Client"
METHOD = re.compile(r'^    (?:private|protected|internal|public) (?:static |override |async )*[\w?<>]+ (\w+)\(')
SURFACE = re.compile(r'\bnew (\w*(?:Dialog|Popup|Window)|TabContainer|FoldableContainer|OptionButton|ItemList)\b')
CONTROL = re.compile(r'(?:\.|\b)Name\s*=\s*\$?"([^"]+)"')
ROUTE = re.compile(r'\b(AddDetailTab|AddSection|AddWorkspace|WorkshopTab)\(')


def rows():
    for path in sorted(CLIENT.glob("*.cs")):
        method = ""
        for number, line in enumerate(path.read_text().splitlines(), 1):
            if line.lstrip().startswith("//"):
                continue
            if found := METHOD.search(line):
                method = found[1]
                if method.startswith(("Build", "Open", "Show")):
                    yield path.name, number, method, "builder/action", method
            for pattern, kind in ((SURFACE, "container"), (CONTROL, "identifier"), (ROUTE, "route")):
                for match in pattern.finditer(line):
                    yield path.name, number, method, kind, match[1]


if __name__ == "__main__":
    writer = csv.writer(sys.stdout)
    writer.writerow(("file", "line", "method", "kind", "value"))
    writer.writerows(rows())
