"""Keep synthetic starting states separate from normal campaigns."""
import hashlib
import json
import shutil
import subprocess
import unittest
from pathlib import Path
from unittest.mock import patch

import phase9_fixtures as cases


class ReviewCases(unittest.TestCase):
    def test_digest_table_is_closed_and_excludes_clean_start(self):
        self.assertEqual(list(cases.pins()), [f"p9-{i:02}" for i in range(1, 13)])
        self.assertEqual(len(set(cases.pins().values())), 12)

    def test_wrong_path_rejected(self):
        with self.assertRaises(ValueError):
            cases.collect(cases.HERE / "InternalExportCheck.cs")

    def test_reject_change_and_mislabel(self):
        data = json.dumps({"CurrentDate": "2026-07-10", "FormatVersion": 16}).encode()
        digest = hashlib.sha256(data).hexdigest()
        with patch.object(cases, "CASES", {"p9-01": ("one", "2026-07-10", 16, False)}), \
             patch.object(cases, "pins", return_value={"p9-01": digest}), \
             patch.object(Path, "is_symlink", return_value=False) as linked, \
             patch.object(Path, "is_file", return_value=True), \
             patch.object(Path, "is_dir", return_value=True), \
             patch.object(Path, "stat") as stat, patch.object(Path, "read_bytes", return_value=data) as read:
            stat.return_value.st_nlink = 1
            self.assertEqual(cases.collect(Path("synthetic")), {"p9-01.json": data})
            read.return_value = data + b" "
            with self.assertRaisesRegex(ValueError, "Changed"):
                cases.collect(Path("synthetic"))
            read.return_value = data
            cases.CASES["p9-01"] = ("one", "2026-07-10", 16, True)
            with self.assertRaisesRegex(ValueError, "Wrong campaign"):
                cases.collect(Path("synthetic"))
            linked.side_effect = [False, True]
            with self.assertRaisesRegex(ValueError, "linked"):
                cases.collect(Path("synthetic"))
            linked.side_effect = None
            stat.return_value.st_nlink = 2
            with self.assertRaisesRegex(ValueError, "linked"):
                cases.collect(Path("synthetic"))

    @unittest.skipUnless(shutil.which("zsh"), "Only the Mac launcher uses zsh")
    def test_launcher_refuses_paths_unknown_cases_and_extra_options(self):
        launcher = cases.HERE / "Phase9Review.command"
        for args in (["en", "00", "--debug"], ["ru", "../01"], ["ru", "13"], ["ru", "0"], ["DE", "08"]):
            self.assertEqual(subprocess.run(["zsh", "-f", launcher, *args], check=False).returncode, 2)
