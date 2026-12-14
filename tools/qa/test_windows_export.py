import tempfile
import unittest
from pathlib import Path

from verify_windows_export import check, REQUIRED, RUNTIME


class WindowsExportTests(unittest.TestCase):
    def setUp(self):
        area = tempfile.TemporaryDirectory()
        self.addCleanup(area.cleanup)
        self.root = Path(area.name) / "export"
        self.manifest = self.root.with_suffix(".json")
        (self.root / RUNTIME).mkdir(parents=True)
        for key in REQUIRED:
            (self.root / key).write_bytes(key.encode())
        check(self.root, self.manifest, True)

    def test_exact_copy_and_exclusive_creation(self):
        self.assertEqual(len(REQUIRED), check(self.root, self.manifest))
        with self.assertRaises(FileExistsError):
            check(self.root, self.manifest, True)
        with self.assertRaises(ValueError):
            check(self.root, self.root / "manifest.json", True)

    def test_same_size_pack_change(self):
        pck = self.root / "TERRACE.pck"
        pck.write_bytes(b"X" + pck.read_bytes()[1:])
        with self.assertRaisesRegex(ValueError, "TERRACE.pck"):
            check(self.root, self.manifest)

    def test_missing_runtime(self):
        (self.root / RUNTIME / "coreclr.dll").rename(self.root.parent / "moved.dll")
        with self.assertRaisesRegex(ValueError, "coreclr.dll"):
            check(self.root, self.manifest)

    def test_unexpected_content(self):
        (self.root / RUNTIME / "extra.dll").write_bytes(b"unexpected")
        with self.assertRaisesRegex(ValueError, "extra.dll"):
            check(self.root, self.manifest)


if __name__ == "__main__":
    unittest.main()
