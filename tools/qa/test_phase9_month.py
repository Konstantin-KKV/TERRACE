import csv
import tempfile
import unittest
from pathlib import Path

from phase9_live_take import verify_decode
from phase9_month import CHAPTERS, STAND, playlist


class JulyRouteTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.folder = Path(temp.name)
        (self.folder / "frames").mkdir()
        self.rows = []
        us = 123456
        for position, chapter in enumerate(CHAPTERS):
            for beat in STAND if chapter == "match" else [""]:
                for _ in range(25):
                    i = len(self.rows)
                    self.rows.append([i, us, chapter, 42 * position // (len(CHAPTERS)-1), beat])
                    (self.folder / f"frames/{i:05}.jpg").write_bytes(str(i).encode())
                    us += 231000
        (self.folder / "run.log").write_text(
            "save=absent\nresume=false\nRECEIPT 66.0 + 48\nRESULT 1.0 2026-07-10\nDEPARTURE 0.0 2\n"
            + "".join(f"TAKE {chapter} 0 0\n" for chapter in CHAPTERS)
            + f"NATIVE MONTH PASS {len(self.rows)} frames 42 actions {self.rows[-1][1]} us\n")

    def check(self):
        with (self.folder / "frames.csv").open("w") as stream:
            writer = csv.writer(stream)
            writer.writerow("frame us chapter inputs beat".split())
            writer.writerows(self.rows)
        return playlist(self.folder)

    def test_preserve_delay(self):
        self.rows[29][1] += 150000
        self.assertIn("duration 0.381000\n", self.check())

    def test_missing_away_booking(self):
        for row in self.rows:
            if row[2] == "train":
                row[2] = "journey"
        with self.assertRaisesRegex(ValueError, "missing chapter"):
            self.check()

    def test_unsettled(self):
        with (self.folder / "run.log").open("a") as log:
            log.write("ERROR: Unsettled\n")
        with self.assertRaisesRegex(ValueError, "unsuccessful"):
            self.check()

    def test_missing_interval(self):
        for row in self.rows:
            if row[4] == "Interval":
                row[4] = "Play"
        with self.assertRaisesRegex(ValueError, "stand movement"):
            self.check()

    def test_integer_pts_beyond_one_hundred_seconds(self):
        self.check()
        path = self.folder / "vfr.log"
        def report(drift):
            return "config in time_base: 1/16000\n" + "".join(
                f"pts: {i * 3696 + (drift if i == 500 else 0)} pts_time:{i * .231:.1f}\n"
                for i in range(len(self.rows)))
        path.write_text(report(0))
        verify_decode(self.folder)
        path.write_text(report(9))
        with self.assertRaisesRegex(ValueError, "times differ"):
            verify_decode(self.folder)
