import unittest

from phase9_played import comparable


def draft(title, first, second):
    def layer(index):
        return {"LayerId": f"81ed565c-d956-4cf6-822e-{index:012d}", "Width": 4}
    return {"StandDesigns": [{"Name": title, "Revisions": [
                {"Layers": [layer(first), layer(second)]}, {"Layers": [layer(second)]}]}],
            "Transactions": [{"Amount": -20, "Destination": title + " (revision 1)"}]}


class PlayedTests(unittest.TestCase):
    def signature(self, campaign):
        return comparable(campaign, ("Gate", "Ворота"))

    def test_authored_title_and_ephemeral_keys(self):
        self.assertEqual(self.signature(draft("Gate", 1, 2)), self.signature(draft("Ворота", 3, 4)))

    def test_distinct_work_and_money(self):
        original = self.signature(draft("Gate", 1, 2))
        changed = draft("Gate", 1, 2)
        changed["Transactions"][0]["Amount"] += 1
        self.assertNotEqual(original, self.signature(changed))
        changed = draft("Gate", 1, 2)
        changed["StandDesigns"][0]["Revisions"][0]["Layers"][0]["Width"] += 1
        self.assertNotEqual(original, self.signature(changed))

    def test_reused_key_points_to_different_source(self):
        changed = draft("Gate", 1, 2)
        versions = changed["StandDesigns"][0]["Revisions"]
        versions[1]["Layers"][0] = dict(versions[0]["Layers"][0])
        self.assertNotEqual(self.signature(draft("Gate", 1, 2)), self.signature(changed))

    def test_duplicate_identity_and_unknown_title(self):
        with self.assertRaisesRegex(ValueError, "duplicate"):
            self.signature(draft("Gate", 1, 1))
        with self.assertRaisesRegex(ValueError, "title"):
            self.signature(draft("XYZ", 1, 2))
