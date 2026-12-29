import unittest

from phase9_country_prints import reconcile


class FounderRegister(unittest.TestCase):
    def setUp(self):
        self.one = {"id":"30000000-0000-0000-0000-000000000001","group":"20000000-0000-0000-0000-000000000001",
                    "chair":True,"circuit":"test","sheet":None,"cell":None}
        self.two = dict(self.one, chair=False, id="30000000-0000-0000-0000-000000000002", sheet=17, cell=2)
        self.plate = {"id":"P-002","assignment":"fictional founder "+self.two["id"],"sha256":"A"}

    def test_prioritize_the_unpictured_chair(self):
        counts, work = reconcile([self.one,self.two],[self.plate])
        self.assertEqual(counts,[["test",1,2,1,1,1]])
        self.assertEqual([self.one["id"]],[r[0] for r in work])

    def test_no_collisions(self):
        for changed in [dict(self.two,chair=True),dict(self.two,id=self.one["id"]),
                        dict(self.two,cell=7),dict(self.two,sheet=15)]:
            with self.assertRaises(ValueError):
                reconcile([self.one,changed],[self.plate])

    def test_spare_or_other_person_cannot_pass_as_a_default(self):
        for owner in ["optional private portrait","fictional founder "+self.one["id"]]:
            with self.assertRaises(ValueError):
                reconcile([self.one,self.two],[dict(self.plate,assignment=owner)])

    def test_reused_source_rejected_even_with_different_numbers(self):
        with self.assertRaises(ValueError):
            reconcile([self.one,self.two],[self.plate,dict(self.plate,id="P-004")])
