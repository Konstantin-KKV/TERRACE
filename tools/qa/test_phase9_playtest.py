"""The protocol is empty by design. Only operators may fill in real observations."""
import csv
from pathlib import Path
import unittest
from unittest.mock import patch

import phase9_playtest as play


class PrivateTrials(unittest.TestCase):
    def test_only_prompts_and_assigned_templates(self):
        with patch.object(play, "collect", return_value={"p9-01.json": b"private"}):
            files = play.kit_files(None)
        self.assertEqual(set(files), {"Scenarios/p9-01.json", "Phase9Review.command", "START-RU.md", "START-EN.md"})
        self.assertNotIn(b"TERRACE_VERIFY_PLAYTEST", files["START-EN.md"])

    def test_anonymous_observation_form_has_only_header(self):
        for lang in ("RU", "EN"):
            with (play.GUIDES / f"PHASE_9_OBSERVATIONS_{lang}.csv").open(encoding="utf-8-sig") as file:
                header, = csv.reader(file)
                self.assertEqual(len(header), 36)
                self.assertEqual(len(set(header)), len(header))

    def test_reject_same_profile(self):
        with patch.object(play, "launch", return_value=(Path("duplicate"), {"edition": "same"})):
            with self.assertRaisesRegex(ValueError, "reuse"):
                play.exercise(None, None)

    def test_reject_language_dependent_progress(self):
        with patch.object(play, "launch", side_effect=[(Path("a"), {"edition": "one"}),
                                                       (Path("b"), {"edition": "two"})]):
            with self.assertRaisesRegex(ValueError, "Language"):
                play.exercise(None, None)

    def test_both_languages_each_case(self):
        def simulate(folder, output, case, language):
            return Path(case + language), dict(edition=case)
        with patch.object(play, "launch", side_effect=simulate):
            self.assertEqual(set(play.exercise(None, None)),
                             {f"p9-{number:02}-{lang}" for lang in ("ru", "en") for number in range(13)})
