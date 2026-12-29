import unittest
from collections import Counter

from phase9_regional_budget import verify_cash, verify_trace, verify_stay


class RegionalBudgetTests(unittest.TestCase):
    def test_trace_separates_a_review_and_a_debit(self):
        rows = [dict(on="2026-07-01", before=91, after=91, actions=[], home={}),
                dict(on="2026-07-08", before=91, after=71, actions=["HomeTicket"], home=None)]
        cmds = Counter({("2026-07-08", "HomeTicket"): 1})
        due = Counter({"2026-07-08": 20})
        check = lambda: verify_trace(rows, "2026-07-01", "2026-07-15", cmds, due)
        self.assertEqual((2, 1, 1), check())
        rows[1]["after"] = 70
        with self.assertRaisesRegex(ValueError, "debit"):
            check()
        rows.pop(0)
        with self.assertRaisesRegex(ValueError, "observation"):
            check()

    def test_personal_account_excludes_group_money(self):
        account = dict(opening=100, spent=10, income=0, cashEnd=90)
        rows = [dict(Id=1, Source="pay", Destination="me", Category="Personal: Starting savings", Amount=100),
                dict(Id=2, Source="me", Destination="shop", Category="item", Amount=-10),
                dict(Id=3, Source="club", Destination="shop", Category="item", Amount=-100)]
        self.assertEqual([1, 2], list(verify_cash(rows, "me", account)))
        rows[1]["Source"] = "club"
        with self.assertRaisesRegex(ValueError, "unbalanced"):
            verify_cash(rows, "me", account)
        rows[1]["Source"] = "me"
        with self.assertRaisesRegex(ValueError, "duplicate"):
            verify_cash(rows+[rows[1]], "me", account)

    def test_both_nights_belong_to_one_ticket(self):
        clock = dict(Origin={"Value": 6}, Destination={"Value": 7}, Matchday=3, Outward=4, Return=4)
        stay = dict(Schedule=clock, Deadline="2026-07-06", Match="2026-07-09", Rooms=10, Fare=75)
        ticket = dict(Stay=stay, Cost=85, Hours=3, TransactionId=4, BookedOn="2026-07-05",
                      Id={"Value": 2}, FixtureId={"Value": 3}, BookedId={"Value": 5})
        proof = dict(RelatedEntityIds=list(range(1, 8)), RestrictedTo=[], Date="2026-07-05")
        verify_stay(ticket, proof, 1, "2026-07-09")
        for receipt in [dict(proof, Date="2026-07-08"), dict(proof, RestrictedTo=["group"]),
                        dict(proof, RelatedEntityIds=[1, 2, 3, 5, 6, 7])]:
            with self.assertRaises(ValueError):
                verify_stay(ticket, receipt, 1, "2026-07-09")
        clock["Return"] = 0
        with self.assertRaises(ValueError):
            verify_stay(ticket, proof, 1, "2026-07-09")
