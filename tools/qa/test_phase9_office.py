import unittest

from datetime import date

from phase9_office import home_path, measure


class Offices(unittest.TestCase):
    def setUp(self):
        self.opening = dict(rows=[dict(group="o", leader="a", members=2)])
        who = [dict(Id=k, BirthDate="1980-07-02") for k in ("a", "b")]
        day = "2030-07-01"
        entry = dict(Id="v", OrganizationId="o", OpenedOn=day, OpenedHistoryId="start", IncumbentAtOpening="a",
                     Outcome=dict(LeaderId="b", HistoryId="out", SuccessionHistoryId="seat", Kind=1,
                                  ConcludedOn=day))
        events = [dict(Id="start", Date=day, Type="LeadershipDecisionOpened", RelatedEntityIds=["v", "o"]),
                  dict(Id="seat", Date=day, Type="LeadershipSuccession", RelatedEntityIds=["b", "o"]),
                  dict(Id="out", Date=day, Type="LeadershipDecisionConcluded", RelatedEntityIds=["v", "o", "b"])]
        self.game = dict(Characters=who, CurrentDate=day, CircuitOrigin=dict(Group="o"), History=events,
                         LeadershipDecisions=[entry], Organizations=[dict(Id="o", LeaderId="b",
                                                                         Members={"a": 5, "b": 4, "c": 7})])

    def test_a_chore_protects_only_the_next_monday(self):
        actions = [dict(on="2026-07-01", actions=["Housework"]), dict(on="2026-07-08", actions=[])]
        sample = dict(underpaid=0, sundays=0, notices=0, cooked=1, support=52, unsupported=0)
        first, end = date(2026, 7, 1), date(2026, 7, 14)
        self.assertEqual(home_path(actions, sample, first, end)["support"], 52)
        sample["support"] = 60
        with self.assertRaises(ValueError):
            home_path(actions, sample, first, end)

    def test_trace_distinguishes_age_and_members_from_elected_successor(self):
        row = measure(self.opening, self.game)
        self.assertEqual((row["original_chair_age"], row["members"], row["elected_changes"],
                          row["own_reviews"], row["own_changes"]), (49, 2, 1, 1, 1))

    def test_same_endpoint_can_hide_two_changes(self):
        self.game["History"].append(dict(Id="return", Date="2030-07-01", Type="LeadershipSuccession",
                                         RelatedEntityIds=["a", "o"]))
        self.game["Organizations"][0]["LeaderId"] = "a"
        row = measure(self.opening, self.game)
        self.assertEqual((row["changed_since_start"], row["own_changes"], row["other_changes"]), (0, 2, 1))

    def test_unrecorded_change_is_rejected(self):
        self.game["Organizations"][0]["LeaderId"] = "a"
        with self.assertRaises(ValueError):
            measure(self.opening, self.game)

    def test_different_person_in_ballot_and_minute(self):
        self.game["LeadershipDecisions"][0]["Outcome"]["LeaderId"] = "a"
        with self.assertRaises(ValueError):
            measure(self.opening, self.game)
