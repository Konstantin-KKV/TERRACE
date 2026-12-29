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

    def test_party_register_counts_and_proximity(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "party.csv"
            with path.open("w", newline="") as output:
                writer = csv.writer(output)
                writer.writerow(("plate", "seed", "people", "feet"))
                for key, seed, n in itertools.product(rows.PLATES, (11, 72), (17, 96, 97, 200, 600, 1008)):
                    points = [f"{650 + (i % 44) * 3.75}:{517 + (i // 44) * 3.75}" for i in range(n)]
                    if key == "modern-arena" and seed == 11 and n == 17:
                        points[0] = "836:559"   # centre stair
                        points[1] = "655:517"   # nearly coincident with 657.5
                    writer.writerow([key, seed, n, " ".join(points)])
            counts = rows.audit_party(path)
            self.assertEqual(sum(c["tickets"] for c in counts.values()), 24216)
            self.assertEqual(sum(c["outside"] for c in counts.values()), 1)
            self.assertEqual(sum(c["overlap"] for c in counts.values()), 1)
            with path.open("a", newline="") as output:
                csv.writer(output).writerow([key, seed, n, " ".join(points)])
            with self.assertRaisesRegex(ValueError, "duplicate"):
                rows.audit_party(path)

    def test_incomplete_party(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "party.csv"
            header = "plate,seed,people,feet\n"
            path.write_text(header)
            with self.assertRaisesRegex(ValueError, "Missing 72"):
                rows.audit_party(path)
            path.write_text(header + "eastern-europe,11,17," + "650:565 " * 17 + "\n")
            with self.assertRaisesRegex(ValueError, "shared"):
                rows.audit_party(path)
