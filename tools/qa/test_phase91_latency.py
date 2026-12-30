from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from phase91_latency import ROUTES, parse, read


def sample(kind, h="a"):
    _, marker, seq = ROUTES[kind]
    lines = ["TERRACE local art catalog ready: 110 members.", "TERRACE start menu ready: slot=1 save=absent"]
    lines.extend(f"LATENCY {key} 150 100" for key in seq.split())
    lines.append(f"GODOT {marker} COST PASS (1280, 720) " + h * 64)
    return "\n".join(lines) + "\n"


class LatencyChecks(unittest.TestCase):
    def test_require_visible_input_in_order(self):
        text = sample("tab")
        self.assertEqual(len(parse(text, "tab")[1]), 8)
        for src, dst in (("100", "160"), ("hq0", "hq1"), ("LATENCY save 150 100", ""),
                         ("save=absent", "save=present"), ("1280", "1279"), ("members.", "WARNING:")):
            with self.subTest(src=src), self.assertRaises(ValueError):
                parse(text.replace(src, dst), "tab")

    def test_one_save_across_six_processes_and_no_ambiguous_repeats(self):
        with TemporaryDirectory() as d:
            base = Path(d)
            for name in ROUTES:
                for i in range(1, 4):
                    dest = base / f"{name}{i}"
                    dest.mkdir()
                    (dest / "run.log").write_text(sample(name))
            self.assertEqual(len(read([base])), 45)
            with self.assertRaises(ValueError):
                read([base, base])
            (base / "load1/run.log").write_text(sample("load", "b"))
            with self.assertRaises(ValueError):
                read([base])
