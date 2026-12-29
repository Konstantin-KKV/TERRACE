import unittest

from phase9_stadium_studies import census, trace


class StudyTests(unittest.TestCase):
    def setUp(self):
        self.fixture = "a" * 32
        self.row = f"OPENING-GROUND test {'1'*32} {self.fixture} {'b'*32} modern-arena 2 55200"
        self.native = [f"DEPARTURE test results=1 fixture={self.fixture}",
                       f"ARRIVAL {self.fixture} modern-arena 2 image=modern-arena label=STUDY",
                       "GODOT HOLD PASS EN"]
        self.control = census([self.row], {"test": 1})[1:]

    def test_multiple_clubs_can_share_a_visit(self):
        groups, places, matches = census([self.row, self.row.replace("1"*32, "2"*32)], {"test": 2})
        self.assertEqual((len(groups), len(places), len(matches)), (2, 1, 1))

    def test_duplicate_group_or_changed_grounds_fail(self):
        other = self.row.replace("1"*32, "2"*32)
        for second in [self.row, other.replace("b"*32, "c"*32), other.replace("55200", "1")]:
            with self.assertRaises(ValueError):
                census([self.row, second], {"test": 2})

    def test_no_invented_plates_or_tiers(self):
        for row in [self.row.replace("modern-arena", "fiction"), self.row.replace(" 2 ", " 3 ")]:
            with self.assertRaises(ValueError):
                census([row], {"test": 1})

    def test_fallback_must_retain_layout_and_omit_image(self):
        self.assertEqual(trace(self.native, *self.control), ("test", "EN", self.fixture))
        with self.assertRaises(ValueError):
            trace(self.native, *self.control, fallback=True)
        self.native[1] = self.native[1].replace("image=modern-arena", "image=")
        trace(self.native, *self.control, fallback=True)
        with self.assertRaises(ValueError):
            trace(self.native, *self.control)
        self.native[1] = self.native[1].replace("modern-arena 2", "italian-curved 1")
        with self.assertRaises(ValueError):
            trace(self.native, *self.control, fallback=True)

    def test_incomplete_or_failed_run_not_coverage(self):
        for log in (self.native[:-1], self.native + ["ERROR: layout"]):
            with self.assertRaises(ValueError):
                trace(log, *self.control)
