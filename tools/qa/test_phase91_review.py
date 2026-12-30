"""Self-tests for retention and the limits of the Phase 9.1 offline review."""
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from phase91_parts import partition
from phase91_month import encode
from phase91_words import review


class Phase91Review(unittest.TestCase):
    def test_stand_mix_requires_both_replay_and_archive(self):
        for log in ("", "LIVE TAKE PASS", "archive=true", "LIVE TAKE PASS archive=false"):
            with self.subTest(log=log), TemporaryDirectory() as work:
                folder = Path(work)
                (folder / "run.log").write_text(log)
                with self.assertRaisesRegex(ValueError, "archive proof"):
                    encode(folder, Path("not-invoked"), stand=True)
                self.assertFalse((folder / "take.ffconcat").exists())

    def test_partition_keeps_a_whole_last_block(self):
        self.assertEqual(partition([22, 14, 14, 19], 30, 50), (2, 4))
        self.assertEqual(partition([25, 25, 18, 12, 21, 21], 30, 50), (2, 4, 6))

    def test_partition_never_truncates(self):
        for sizes in [[], [51], [35, 18], [0, 40]]:
            with self.assertRaises(ValueError):
                partition(sizes, 30, 50)

    def test_text_flags_without_replacing_proper_names_or_counting_keys(self):
        with TemporaryDirectory() as work:
            folder = Path(work)
            data = {"page": "shirt", "entries": [
                ["a", "Майка PNG", "/root/a"],
                ["b", "Esc TERRACE", "/root/b"],
                ["c", "North Stand Collective", "/root/c"]]}
            (folder / "01-words.json").write_text(json.dumps(data))
            self.assertEqual(review(folder, ["shirt"], "ru"), [("shirt", 3, 3, 1)])
            self.assertEqual(review(folder, ["shirt"], "en"), [("shirt", 3, 0, 1)])
            with self.assertRaises(ValueError):
                review(folder, ["other-page"], "ru")
            with self.assertRaises(ValueError):
                review(folder, ["shirt", "another"], "ru")
