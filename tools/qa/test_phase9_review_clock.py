import unittest

from phase9_review_clock import inspect


def sample():
    rows = []
    for part, start, n in (("first", 0, 33), ("seek", 1.536, 7), ("resume", 2.136, 7)):
        for i in range(n):
            t = start + i/10
            rows.append([part, t, t, t*1.1, 1.1, t*1.1, 0, 0])
    return rows


class ClockTests(unittest.TestCase):
    def test_one_rate_for_both_sides(self):
        for row in inspect(sample(), False):
            self.assertEqual((0, 0), (row["pair_ms"], row["p95_ms"]))

    def test_lost_or_invented_voice(self):
        with self.assertRaisesRegex(ValueError, "Unrecorded"):
            inspect(sample(), True)
        quiet = sample()
        for row in quiet:
            row[3] = -1
        self.assertEqual(sum(r["singing"] for r in inspect(quiet, True)), 0)
        with self.assertRaisesRegex(ValueError, "missing"):
            inspect(quiet, False)

    def test_wrong_seek_or_pause(self):
        for offset in (33, 40):
            rows = sample()
            rows[offset][2] = 0
            with self.assertRaisesRegex(ValueError, "Seek|Resume"):
                inspect(rows, False)

    def test_two_feeds_drifting_together(self):
        rows = sample()
        for row in rows:
            row[3] += .4
            row[5] += .4
        with self.assertRaisesRegex(ValueError, "drift"):
            inspect(rows, False)

    def test_detached_drum(self):
        rows = sample()
        for row in rows:
            row[5] += .2
        with self.assertRaisesRegex(ValueError, "drum"):
            inspect(rows, False)

    def test_wrong_shape_or_incomplete_timeline(self):
        for rows in ([], sample()[:-7], sample()[1:7], sample()[::-1], [["first", 1]], sample()+sample()):
            with self.assertRaises(ValueError):
                inspect(rows, False)

    def test_nan_position(self):
        rows = sample()
        rows[17][3] = float("nan")
        with self.assertRaisesRegex(ValueError, "Malformed"):
            inspect(rows, False)


if __name__ == "__main__":
    unittest.main()
