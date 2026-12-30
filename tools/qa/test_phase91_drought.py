import unittest

from phase91_drought import activity, longest


class Seasons(unittest.TestCase):
    def test_inactive_season_breaks_a_run_and_first_tie_wins(self):
        self.assertEqual(longest(set()), (0, None))
        self.assertEqual(longest({0, 1, 3, 4}), (2, 0))
        self.assertEqual(longest({0, 2, 3, 4}), (3, 2))

    def test_different_organizations_and_july_boundary(self):
        game = dict(MatchdayPlans=[
            dict(OrganizationId="group", Outcome=dict(ResolvedOn="2027-06-30", AttendeeIds=["a"])),
            dict(OrganizationId="group", Outcome=dict(ResolvedOn="2027-07-01", AttendeeIds=[]))],
            FanzineIssues=[dict(OrganizationId={"Value": "group"}, PublishedOn="2028-07-01")],
            CommunityEvents=[], Choreographies=[],
            History=[dict(Id=1, Type="LeadershipSuccession", RelatedEntityIds=["other"], Date="2028-07-01"),
                     dict(Id=2, Type="RotaElder", RelatedEntityIds=["group"], Date="2028-07-01")],
            TriggeredEvents=[dict(OrganizationId="other", TriggeredOn="2026-07-01"),
                             dict(OrganizationId="group", TriggeredOn="2029-07-01")])
        r = activity(game, "group", 3)
        self.assertEqual((r["active"], r["quiet_active"], r["longest_active_quiet"]), (2, 2, 1))
        self.assertEqual((r["starts_july"], r["through_june"], r["longest_no_prompt"]), (2026, 2027, 3))
        self.assertEqual((r["quiet_with_history"], r["successions"], r["elder_handoffs"]), (1, 0, 1))
        self.assertEqual(activity(game, "other", 3)["successions"], 1)
        self.assertEqual((r["renewals"], r["unresolved_at_end"]), (0, 1))
        game["TriggeredEvents"][1].update(SelectedChoiceId="renew-confidence", ResolvedOn="2029-07-07")
        updated = activity(game, "group", 3)
        self.assertEqual((updated["renewals"], updated["unresolved_at_end"]), (1, 0))
