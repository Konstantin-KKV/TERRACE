from pathlib import Path
import tempfile
import unittest

import phase9_evidence as evidence


class EvidenceTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()
        (self.root / "run.log").write_text("https://godotengine.org\nPASS\n")

    def row(self, name):
        return evidence.record(self.root, evidence.BASE, "P9-A02", name)

    def test_roundtrip_and_tamper(self):
        index = self.root / "index.csv"
        header = ",".join(evidence.FIELDS) + "\n"
        row = ",".join(self.row("run.log")) + "\n"
        index.write_text(header + row)
        self.assertEqual(1, evidence.read_index(index))
        index.write_text(header + 2 * row)
        with self.assertRaises(ValueError):
            evidence.read_index(index)
        index.write_text(header + row)
        (self.root / "run.log").write_text("FAIL\n")
        with self.assertRaises(ValueError):
            evidence.read_index(index)

    def test_private_art_and_paths(self):
        (self.root / "other.log").symlink_to(self.root / "run.log")
        for name in ("../run.log", "./run.log", "other.log", "C:\\run.log", "/run.log",
                     ".godot/trace.log", "slot.json", "x/y/../../run.log"):
            with self.subTest(name=name), self.assertRaises(ValueError):
                self.row(name)

    def test_reject_private_log(self):
        for text in ("/Users/example/work", "C:\\Users\\example", "/home/example", '{"FormatVersion":305}'):
            (self.root / "run.log").write_text(text)
            with self.assertRaises(ValueError):
                self.row("run.log")

    def test_incomplete_capture(self):
        (self.root / "image.png").write_bytes(b"\x89PNG\r\n\x1a\n")
        with self.assertRaises(ValueError):
            self.row("image.png")
