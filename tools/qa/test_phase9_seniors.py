import unittest

from phase9_seniors import audit_service


class SeniorEvidence(unittest.TestCase):
    def setUp(self):
        def event(kind, day, *keys):
            return dict(Type=kind, Date=f"2030-01-{day:02}", Id=str(day), RelatedEntityIds=list(keys))

        self.events = [
            event("NpcNewcomerIntroduced", 1, "g", "mentor", "pupil", "a"),
            event("NpcNewcomerIntroduced", 2, "g", "mentor", "pupil", "b"),
            event("NpcSupporterMatchdayDuty", 5, "pupil", "mentor", "g", "c"),
            event("NpcSupporterMatchdayDuty", 6, "pupil", "mentor", "g", "d"),
            event("NpcSupporterRoleEarned", 6, "pupil", "mentor", "g", "d", "6"),
            event("NpcLeaderSteppedBack", 6, "mentor", "g"),
            event("LeadershipSuccession", 6, "pupil", "g")]
        self.bids = [dict(CharacterId="pupil", OrganizationId="g", AdmittedBy=0, NominatedByNpc=True,
                          NominatedOn="2030-01-03", ResolvedOn="2030-01-04", Recommendation=dict(CharacterId="mentor"))]
        self.plans = {e["RelatedEntityIds"][3]: dict(Venue=0, Cost=20,
                      Outcome=dict(ResolvedOn=e["Date"], AttendeeIds=["mentor"] + (["pupil"] if i >= 2 else [])))
                      for i, e in enumerate(self.events[:4])}

    def office(self, person="actor"):
        return audit_service("g", person, self.events, self.bids, self.plans)

    def test_exact_training_path(self):
        self.assertEqual(self.office(), ("2030-01-06", "mentor", "pupil"))
        self.events.pop(-2)
        self.assertIsNone(self.office())

    def test_taking_the_players_consent_for_granted(self):
        with self.assertRaises(ValueError):
            self.office("pupil")

    def test_role_without_final_duty(self):
        self.events[4]["RelatedEntityIds"][-1] = "5"
        with self.assertRaises(ValueError):
            self.office()

    def test_second_meeting_must_be_paid(self):
        self.plans["b"]["Cost"] = 0
        with self.assertRaises(ValueError):
            self.office()

    def test_sponsor_must_work_with_the_pupil(self):
        self.plans["d"]["Outcome"]["AttendeeIds"].remove("mentor")
        with self.assertRaises(ValueError):
            self.office()
