import itertools
import unittest

from phase9_rulings import ARMS, CLIMATES, HORIZONS, SEEDS, measure


class PolicyPairs(unittest.TestCase):
    def setUp(self):
        self.terms = []
        self.rows = []
        for climate, seed, arm in itertools.product(CLIMATES, SEEDS, ARMS):
            where = dict(climate=climate, seed=str(seed), filed=arm)
            reports = str(int(arm == "True"))
            self.terms.append(dict(where, ordinal="1", opened="2026-07-01", adopted="2026-07-22",
                                   effective="2026-08-05", before="Ground", after="Ground", ruling="Retain",
                                   submissions=reports, unserved="2", decision="1"*32, implementation="2"*32))
            for year in HORIZONS:
                self.rows.append(dict(where, years=str(year), date=f"{2026+year}-07-01", first="Retain",
                                      scope="Ground", terms="1", retained="1", changed="0", suspended="False",
                                      repealed="False", reinstated="False", continuous="True", digest="A"*64))

    def test_pairs_by_key(self):
        result = list(measure(self.terms, reversed(self.rows)))
        self.assertEqual(len(result), 15)
        self.assertEqual(result[-1]["report_unchanged"], 18)
        self.assertEqual(result[-1]["differentScope"], 0)

    def test_missing_arm(self):
        with self.assertRaises(ValueError):
            list(measure(self.terms, self.rows[:-5]))

    def test_premature_change(self):
        self.terms[9]["effective"] = "2026-08-04"
        with self.assertRaises(ValueError):
            list(measure(self.terms, self.rows))

    def test_duplicated_receipt(self):
        self.terms[0]["implementation"] = self.terms[0]["decision"]
        with self.assertRaises(ValueError):
            list(measure(self.terms, self.rows))

    def test_false_reinstatement(self):
        self.rows[19]["reinstated"] = "True"
        with self.assertRaises(ValueError):
            list(measure(self.terms, self.rows))

    def test_same_evidence_in_both_arms(self):
        self.terms[1]["submissions"] = "0"
        with self.assertRaises(ValueError):
            list(measure(self.terms, self.rows))
