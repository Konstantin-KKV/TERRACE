"""Guard replay coverage, settings and frame statistics without generating screenshots."""
import unittest

from phase9_stand import GRID, intervals, check_layers


class StandTests(unittest.TestCase):
    def test_slowest_percent_uses_mean_duration_and_rounds_up(self):
        observations = intervals([5] * 99 + [20, 30])
        self.assertEqual(observations["slowest_1pct_fps"], 40)
        self.assertEqual(observations["over_16_67"], 2)
        self.assertAlmostEqual(observations["seconds"], .545)

    def test_bad_samples_refused(self):
        for bad in ([], [0], [1, -3], [float("nan")], [float("inf")]):
            with self.assertRaises(ValueError):
                intervals(bad)

    def test_mismatch_and_missing_attempt(self):
        self.assertEqual(len(GRID), 19)
        key = ((1280, 720), 1, True, True)
        trials = [(2, "first"), (2, "repeat"), (200, "first"), (600, "first"),
                  (1008, "first"), (1008, "repeat")]
        rows = [dict(people=n, label=attempt) for n, attempt in trials]
        display = [dict(people=n, attempt=attempt, holders=min(7, n), quality=1, night=True, mask=125)
                   for n, attempt in trials]
        check_layers(key, display, rows)
        with self.assertRaises(ValueError):
            check_layers(key, display[:-1], rows)
        for option in (dict(holders=7), dict(quality=2), dict(night=False), dict(mask=255), dict(attempt="repeat")):
            with self.assertRaises(ValueError):
                check_layers(key, [display[0] | option] + display[1:], rows)


if __name__ == "__main__":
    unittest.main()
