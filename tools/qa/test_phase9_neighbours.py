import unittest
from datetime import date

from phase9_neighbours import household, city


class NeighboursTests(unittest.TestCase):
    def test_paid_month_can_end_after_sample_without_claiming_unspent_hours(self):
        plan = dict(Kind=5, On="2036-06-18", Hours=1, TransactionId="payment")
        activities = [plan] + [dict(Kind=1, On=day, TransactionId=None, Hours=3)
                               for day in ("2036-06-22", "2036-06-29")]
        bills = {"payment": dict(Amount=-20, Date=plan["On"], Source="me")}
        career = dict(Activities=activities)
        step = household(career, "me", bills, date(2036, 7, 1))
        self.assertEqual((step["prepaid_done"], step["pending"], step["prepaid_hours"]), (2, 2, 7))
        with self.assertRaises(ValueError):
            household(career, "me", bills, date(2036, 7, 7))
        activities.append(plan)
        with self.assertRaises(ValueError):
            household(career, "me", bills, date(2036, 7, 1))

    def test_one_family_sunday_settles_on_the_day_without_claiming_an_entire_month(self):
        plan = dict(Kind=6, On="2036-06-18", Hours=1, TransactionId="payment")
        bills = {"payment": dict(Amount=-5, Date=plan["On"], Source="me")}
        career = dict(Activities=[plan])
        with self.assertRaises(ValueError):
            household(career, "me", bills, date(2036, 6, 22))
        career["Activities"].append(dict(Kind=1, On="2036-06-22", TransactionId=None, Hours=3))
        one = household(career, "me", bills, date(2036, 7, 23))
        self.assertEqual((one["pending"], one["prepaid_cost"], one["prepaid_hours"]), (0, 5, 4))
        bills["payment"]["Amount"] = -20
        with self.assertRaises(ValueError):
            household(career, "me", bills, date(2036, 7, 23))

    def test_workmate_requires_last_week_same_host_not_simply_another_payment(self):
        charges, history, meetings = {}, {}, {}
        work = dict(RecordId=dict(Value="shift"), Kind=3, On="2026-10-07", Hours=3, TransactionId=None)
        career = dict(CityVisits=[], Activities=[work])
        for on in ("2026-10-07", "2026-10-14"):
            receipt = "visit" + on
            career["CityVisits"].append(dict(Payment=on, Meeting=dict(Value=on), Receipt=dict(Value=receipt),
                                             Host=dict(Value="host"), Group=dict(Value="g"), On=on))
            charges[on] = dict(Amount=-3, Source="me", Date=on)
            meetings[on] = dict(Kind=0, Hours=2, Counterpart=dict(Value="host"), On=on)
            history[receipt] = dict(Type="CityVisit", Date=on, RelatedEntityIds=["me", "g", "host", on, on])
            history[on] = dict(Type="CityInvitationDeclined", Date=on, RelatedEntityIds=["me", "host", receipt])
        with self.assertRaises(ValueError):
            city(career, "me", charges, history, meetings)
        history[work["On"]].update(Type="CityInvitationAccepted")
        history[work["On"]]["RelatedEntityIds"].append("shift")
        report, _ = city(career, "me", charges, history, meetings)
        self.assertEqual((report["followups"], report["city_hours"], report["city_cost"]), (1, 7, 6))
        charges[on]["Source"] = "g"
        with self.assertRaises(ValueError):
            city(career, "me", charges, history, meetings)
