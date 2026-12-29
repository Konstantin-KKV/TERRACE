import unittest

from phase9_seed_pairs import contrast


def pair_side(seed):
    days = [dict(date='2026-07-01', available='Vote', preferred='Vote', selection='Vote', balance='99')]
    return days, dict(RandomSeed=seed, CurrentDate='2026-07-02',
                      Fixtures=[dict(Id='one', Date='2026-07-01', HomeClubId='club', AwayClubId='other',
                                     Result=dict(HomeGoals=seed, AwayGoals=0))])


class Pairs(unittest.TestCase):
    def test_isolate_differences(self):
        left, right = pair_side(1), pair_side(2)
        row = contrast(left, right)
        self.assertEqual((row['changedDays'], row['changedScore']), (0, 1))
        right[0][0]['balance'] = '98'
        right[1]['Fixtures'][0]['Result'] = None
        row = contrast(left, right)
        self.assertEqual((row['balance'], row['changedDays'], row['changedScore'], row['changedResolution']),
                         (1, 1, 0, 1))
        right[1]['Fixtures'][0]['AwayClubId'] = 'third'
        row = contrast(left, right)
        self.assertEqual((row['paired'], row['unpaired'], row['changedScore']), (0, 2, 0))

    def test_reject_duplicate_and_unaligned(self):
        with self.assertRaises(ValueError):
            contrast(pair_side(1), pair_side(1))
        left, right = pair_side(1), pair_side(2)
        right[0][0]['date'] = '2026-07-02'
        with self.assertRaises(ValueError):
            contrast(left, right)
        right = pair_side(2)
        right[1]['Fixtures'] *= 2
        with self.assertRaises(ValueError):
            contrast(left, right)


if __name__ == '__main__':
    unittest.main()
