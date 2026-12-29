import csv
import tempfile
import unittest
from pathlib import Path

from phase9_live_take import playlist


class TakeTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.folder = Path(temp.name)
        (self.folder / "frames").mkdir()
        self.rows = []
        us = 123456
        for light in (0, 4):
            for moment in "Arrival Entrance Display Play Interval Tension OurGoals Whistle Response".split():
                for _ in range(18):
                    frame = len(self.rows)
                    mood = {"Whistle": 9, "OurGoals": 8}.get(moment, 0)
                    self.rows.append([frame, us, light, moment, mood, 1, light])
                    (self.folder / f"frames/{frame:05}.jpg").write_bytes(str(frame).encode())
                    us += 191234

    def check(self):
        with (self.folder / "frames.csv").open("w") as stream:
            writer = csv.writer(stream)
            writer.writerow("frame us light moment mood playing study".split())
            writer.writerows(self.rows)
        return playlist(self.folder)

    def test_exact_intervals(self):
        self.assertEqual(self.check().count("duration 0.191234\n"), len(self.rows)-1)

    def test_jump(self):
        self.rows[19][1] += 80000
        with self.assertRaisesRegex(ValueError, "capture gap"):
            self.check()

    def test_missing_beat(self):
        for row in self.rows:
            if row[2:4] == [4, "Display"]:
                row[5] = 0
        with self.assertRaisesRegex(ValueError, "playback order"):
            self.check()

    def test_study_failed_to_reach_stage(self):
        self.rows[-1][-1] = 0
        with self.assertRaisesRegex(ValueError, "lighting"):
            self.check()
