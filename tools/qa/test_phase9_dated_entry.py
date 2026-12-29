import unittest

from phase9_dated_entry import check_trace


class EntryReview(unittest.TestCase):
    def test_gate_requires_real_command_and_matching_condition(self):
        day = "2032-09-29"
        row = dict(date="2036-07-01", considered=1)
        offer = dict(match=1, on=day, date="2032-10-03", identification=True, home=True, applied=True,
                     registration=None, after=False, reasons=[None])
        weeks = [dict(on=day, actions=["Register", "HomeTicket"])]
        self.assertEqual(dict(blocked_home=0, blocked_away=0, paid=1), check_trace([offer], weeks, row))
        for edit in (dict(identification=False), dict(applied=False), dict(after=True), dict(registration="Closed"),
                     dict(date=day), dict(on="2032-09-28")):
            with self.assertRaises(ValueError):
                check_trace([offer | edit], weeks, row)
        hold = offer | dict(applied=False, after=True, reasons=["Registration required"])
        weeks[0]["actions"] = []
        self.assertEqual(dict(blocked_home=1, blocked_away=0, paid=0), check_trace([hold], weeks, row))
        with self.assertRaisesRegex(ValueError, "bypass"):
            check_trace([hold | dict(reasons=[None])], weeks, row)
        with self.assertRaisesRegex(ValueError, "duplicate"):
            check_trace([hold, hold], weeks, row | dict(considered=2))
