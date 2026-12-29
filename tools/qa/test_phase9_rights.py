"""Source and release scope cannot be inferred from a byte match."""
import unittest
from unittest.mock import patch
from pathlib import Path
import phase9_rights as rights


class PrivateInventory(unittest.TestCase):
    def row(self, key="one"):
        return rights.item("kit", key, "0" * 64, "kit.zip", "copied", "unverified", "none", "text")

    def test_hash_does_not_approve(self):
        item = self.row()
        self.assertEqual((item["distribution"], item["license_evidence"], item["creation_date"]),
                         ("hold", "unknown", "unknown"))
        for key in ("distribution", "commercial_clearance"):
            with self.assertRaises(ValueError):
                rights.check_records([{**item, key: "approved"}])

    def test_no_aliases_or_formulas(self):
        with self.assertRaises(ValueError):
            rights.check_records([self.row(), self.row("ONE")])
        for bad in ("=bad", " @bad", "/Users/test", "outside\nrecord", "outside\tpath"):
            with self.assertRaises(ValueError):
                self.row(bad)

    def test_assembly_offset_and_ambiguous_copy(self):
        self.assertEqual(rights.verify_body(b"re-data", b"data", "sample"), 3)
        for payload in (b"", b"old", b"aa"):
            with self.assertRaises(ValueError):
                rights.verify_body(b"aaa", payload, "sample")

    def test_private_faces_are_three_pairs_and_require_prototype(self):
        pins = rights.font_pins()
        self.assertEqual({name.rsplit("-", 1)[0] for name in pins}, {"ibm-plex-mono", "ibm-plex-sans", "oswald"})
        folder = Path("test/workshop-type")
        with patch.object(Path, "is_symlink", return_value=False), patch.object(Path, "is_file", return_value=True), \
             patch.object(Path, "iterdir", return_value=[folder / (name + ".woff") for name in pins]), \
             patch.object(rights, "digest", side_effect=lambda path: pins[path.stem]):
            with self.assertRaisesRegex(ValueError, "prototype"):
                list(rights.workshop(Path("test"), {}))
            sources = {sha: [("prototype", name + "-600-normal-test.woff")] for name, sha in pins.items()}
            self.assertEqual(len(list(rights.workshop(Path("test"), sources))), 6)

    def test_authored_cues_and_plates_remain_on_hold(self):
        counts = rights.check_records(list(rights.authored()))
        self.assertEqual((counts["symbol"], counts["cue"], counts["ground"]), (19, 2, 9))
