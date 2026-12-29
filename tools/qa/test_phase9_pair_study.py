import unittest

from phase9_pair_study import inspect


def sample():
    return dict(resolution="(1920, 1080)", scale=1, played="a"*64, preset=1,
                timings=[dict(light=light, warm=warm, ticks=list(range(0, 3500000, 14000)), public=[353, 376])
                         for light, warm in [(0, True), (0, False), (4, False)]],
                cycles=[dict(nodes=4060, orphans=0, resources=20, frame_connections=0, resize_connections=3,
                             open_us=50000, static=12, buffers=22, textures=18) for _ in range(6)],
                resizes=[dict(requested=str(size), us=27000)
                         for size in [(1280,720), (2560,1440), (1366,768), (1920,1080)]])


class PairTests(unittest.TestCase):
    def test_exclude_warmup_and_check_real_timing(self):
        rows = list(inspect(sample(), "case"))
        self.assertEqual([(r["light"], r["frames"], r["p99_ms"]) for r in rows], [(0,249,14), (4,249,14)])

    def test_connection_growth(self):
        trace = sample()
        trace["cycles"][-1]["resize_connections"] += 1
        with self.assertRaisesRegex(ValueError, "resize_connections"):
            list(inspect(trace, "case"))

    def test_unknown_audience(self):
        trace = sample()
        for row in trace["timings"]:
            row["public"] = [0,0]
        self.assertEqual(len(list(inspect(trace, "fallback"))), 2)
        with self.assertRaisesRegex(ValueError, "illustration"):
            list(inspect(trace, "case"))

    def test_clipped_replay(self):
        trace = sample()
        trace["timings"][-1]["ticks"] = [0,100000]
        with self.assertRaisesRegex(ValueError, "incomplete"):
            list(inspect(trace, "case"))
