import csv
import hashlib
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import identity_assets as art


class ArtReferences(unittest.TestCase):
    def test_source_only_build_does_not_claim_installed_media_or_clearance(self):
        with tempfile.TemporaryDirectory() as folder:
            index = Path(folder) / "media.csv"
            self.assertEqual(688, art.review(output=index))
            with index.open() as stream:
                rows = list(csv.DictReader(stream))
            self.assertEqual(505, sum(row["source"] == art.books.LIBRARY for row in rows))
            self.assertEqual(48, sum(row["use"] == "optional private portrait" for row in rows))
            chairs = [r for r in rows if r["register"] == "regional-founding-chairs.json"]
            self.assertEqual(len(chairs),11)
            self.assertEqual(len({r["use"] for r in chairs}),11)
            self.assertEqual([r["library_path"] for r in chairs],
                             [f"portraits/circuit/P-{n}.png" for n in range(484,495)])
            self.assertTrue(all(row["release"] == row["installed_checked"] == "False"
                                and row["commercial_clearance"] == "pending" for row in rows))
            with self.assertRaises(FileExistsError):
                art.review(output=index)

    def test_changed_authority_and_unregistered_contact_sheets_fail_closed(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder).resolve()
            altered = root / "changed.csv"
            altered.write_text(art.BASE.read_text(encoding="utf-8-sig").replace("development-only","approved",1))
            with patch.object(art, "BASE", altered), self.assertRaises(ValueError):
                art.review()
            file = root / "stadium" / "sheet.png"
            file.parent.mkdir()
            file.write_bytes(b"fixture")
            with self.assertRaisesRegex(ValueError, "Unregistered"):
                art.check_entries([],root)
            entry = ("stadium/sheet.png",hashlib.sha256(b"fixture").hexdigest().upper(),
                     "source","plate","study","credit pending","pending","local.csv")
            art.check_entries([entry],root)
            file.write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError, "Wrong or missing"):
                art.check_entries([entry],root)

    def test_duplicate_paths_and_missing_attribution_are_rejected(self):
        entry = next(art.library_entries())
        for entries in [[entry,entry], [("../sheet.png",*entry[1:])], [(*entry[:5],"",*entry[6:])]]:
            with self.assertRaisesRegex(ValueError,"Invalid or duplicate"):
                art.check_entries(entries)

    def test_an_assignment_cannot_approve_its_own_release(self):
        altered = art.books.ibai_plates()
        altered[0]["ReleaseAllowed"] = True
        with patch.object(art.books,"ibai_plates",return_value=altered), self.assertRaisesRegex(ValueError,"rights"):
            art.review()
