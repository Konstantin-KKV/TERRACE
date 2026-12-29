import unittest

import phase9_cutouts as audit


class NativeCutoutStudy(unittest.TestCase):
    def test_mirrors_and_coats_do_not_create_new_people(self):
        figures = [(0, 0, 10, 12, 0, 0), (1, 0, 10, 12, 0, 1),
                   (0, 1, 10, 12, -24, 0), (1, 1, 10, 12, 0, 1),
                   (0, 2, 10, 15, 1, 1)]
        counts = audit.repeats(figures)
        self.assertEqual((5, 6, 1), (counts["draws"], counts["near"], counts["same_print"]))

    def test_pair_uses_mean_height_and_strict_thresholds(self):
        sample = [(0, 0, 8, 3, -33, 1), (0, 12.5, 12, 3, -33, 1)]
        self.assertEqual(0, audit.repeats(sample)["near"])
        self.assertEqual(1, audit.repeats(sample)["within_two"])
        self.assertEqual(0, audit.repeats([sample[0], (0, 20, *sample[1][2:])])["within_two"])

    def test_do_not_compare_a_gallery_face_to_the_lower_bank(self):
        key = ("modern-arena", "11", "3", "1", "22")
        frame = {key: (1, [(0, 0, 8, 4, -32, 1), (0, 5, 8, 4, -32, 1)])}
        result = audit.summarise(frame, frame)
        self.assertEqual(2, len(result))
        self.assertFalse(any(c["near_before"] for c in result.values()))

    def test_no_credit_for_moving_resizing_or_losing_people(self):
        key = ("modern-arena", "11", "3", "1", "22")
        original = (7, 5, 8, 4, -32, 1)
        frame = {key: (0, [original])}
        for change in [{}, {key: (0, [])}, {key: (1, [original])},
                       {key: (0, [(6, *original[1:])])}, {key: (0, [(7, 5, 7, *original[3:])])}]:
            with self.assertRaises(ValueError):
                audit.summarise(frame, change)


if __name__ == "__main__":
    unittest.main()
