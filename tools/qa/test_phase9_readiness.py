import unittest

from phase9_readiness import local_count, settlement


class StandCensusTests(unittest.TestCase):
    def setUp(self):
        day, later = "2026-07-01", "2026-07-03"
        self.role = dict(evening="e", chair=True, receipt="r", cost=35, result="Completed", participants=2)
        result = dict(Date=later, Result=1, Participants=["a", "b"], HistoryId="out")
        meeting = dict(Id="e", OrganizationId="g", ScheduledOn=day, EventDate=later, Kind=0, Cost=35,
                       TransactionId="r", SchedulingHistoryId="in", Outcome=result)
        payment = dict(Id="r", Source="g", Date=day, Amount=-35, Category="Community event")
        self.state = dict(CommunityEvents=[meeting], Transactions=[payment],
                          History=[dict(Id="in", Date=day), dict(Id="out", Date=later)])
        self.args = (self.state, dict(group="g"), self.role, day)

    def test_borrowed_table_is_not_a_local_record(self):
        self.assertEqual(local_count(dict(oral=False, history=0, local=False, retrospective=False)), 0)
        with self.assertRaises(ValueError):
            local_count(dict(oral=True, history=1, local=False, retrospective=True))

    def test_personal_mode_cannot_schedule_the_meeting(self):
        self.assertEqual(settlement(*self.args), "Completed")
        self.role["chair"] = False
        with self.assertRaises(ValueError):
            settlement(*self.args)

    def test_personal_charge_does_not_replace_group_receipt(self):
        self.state["Transactions"][0]["Source"] = "a"
        with self.assertRaises(ValueError):
            settlement(*self.args)

    def test_repeated_receipt_fails(self):
        self.state["Transactions"] *= 2
        with self.assertRaises(ValueError):
            settlement(*self.args)

    def test_duplicate_attendee_fails(self):
        self.state["CommunityEvents"][0]["Outcome"]["Participants"] = ["a", "a"]
        with self.assertRaises(ValueError):
            settlement(*self.args)

    def test_history_is_not_optional(self):
        self.state["History"] = self.state["History"][:1]
        with self.assertRaises(ValueError):
            settlement(*self.args)
