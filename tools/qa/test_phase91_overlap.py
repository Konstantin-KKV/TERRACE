from collections import Counter
import unittest

from phase91_overlap import layers, metrics, rect


class QuadStudy(unittest.TestCase):
    def test_clipping_and_shared_edges(self):
        self.assertEqual(layers([(-2, -3, 5, 10), (5, 0, 12, 10)], 10, 10), Counter({1: 100}))
        self.assertEqual(layers([(1, 0, 1, 10), (11, 0, 12, 4)], 10, 10), Counter())

    def test_interval_multiplicity(self):
        samples = [(1, 0, 5, 2), (3, 0, 7, 2), (4, 1, 5, 2)]
        self.assertEqual(layers(samples, 10, 10), Counter({1: 8, 2: 3, 3: 1}))

    def test_garment_border_and_scale(self):
        data = metrics()
        self.assertEqual(rect((200, 400, 338, 12, -24, 0), data), (99.5, 53, 300.5, 402))
        self.assertEqual(rect((200, 400, 338, 12, 0, 1), data), (104, 53, 296, 402))
