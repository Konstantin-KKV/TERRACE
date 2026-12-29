import csv
import itertools
from pathlib import Path
import tempfile
import unittest

import phase9_rows as rows


class GangwayStudy(unittest.TestCase):
    def test_surveyed_landings_and_stairs(self):
        for venue, x, y in (("compact-english", 337, 597), ("balkan-terrace", 815, 395),
                            ("modern-arena", 837, 551), ("south-american", 524, 509),
                            ("italian-curved", 349, 540), ("eastern-europe", 390, 526)):
            self.assertTrue(rows.bad_lower(venue, x, y), (venue, x, y))
            self.assertFalse(rows.bad_lower(venue, 733, 554), venue)

    def test_exits_and_upper_edge(self):
        for venue, x, y in (("modern-arena", 558, 375), ("south-american", 814, 256),
                            ("italian-curved", 464, 428), ("italian-curved", 790, 481)):
            self.assertTrue(rows.bad_upper(venue, x, y), (venue, x, y))
        self.assertFalse(rows.bad_upper("modern-arena", 725, 377))
        self.assertFalse(rows.bad_upper("south-american", 719, 225))
        self.assertFalse(rows.bad_upper("italian-curved", 735, 425))

    def test_duplicate_or_missing_observations(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "sample.csv"
            with path.open("w", newline="") as output:
                writer = csv.writer(output)
                writer.writerow(("plate", "seed", "people", "wide", "study", "total", "upper", "feet"))
                sample = ["modern-arena", 11, 0, 0, 100, 1, 0, "742:562"]
                writer.writerow(sample)
                output.flush()
                with self.assertRaisesRegex(ValueError, "Missing"):
                    rows.audit(path)
                writer.writerow(sample)
            with self.assertRaisesRegex(ValueError, "duplicate"):
                rows.audit(path)

    def test_report_individual_bands(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "sample.csv"
            with path.open("w", newline="") as output:
                writer = csv.writer(output)
                writer.writerow(("plate", "seed", "people", "wide", "study", "total", "upper", "feet"))
                for key, seed, people, wide, value in itertools.product(
                        rows.PLATES, (11, 72), (0, 3, 200), (0, 1), (100, 22, 0)):
                    upper = int(bool(value and wide and key in rows.UPPER))
                    points = (["836:255"] if upper else []) + (["742:562"] if value else [])
                    if value == 100:
                        points.append("754:562")
                    writer.writerow([key, seed, people, wide, value, len(points), upper, " ".join(points)])
            counts = rows.audit(path)
            self.assertEqual(counts["italian-curved"]["outside_upper"], 12)
            self.assertEqual(counts["compact-english"]["outside_lower"], 0)
