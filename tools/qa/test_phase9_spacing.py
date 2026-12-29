import unittest

from phase9_spacing import measure


class SpacingTests(unittest.TestCase):
    def test_empty_and_invalid_samples(self):
        for rows in ([], [["Label", "", 4, True]], [["HBoxContainer", "", True, False]]):
            with self.assertRaises(ValueError):
                measure(rows, True)

    def test_unresolved_variation_or_wrong_direction(self):
        for variant, size in (("TerraceRow12",4), ("TerraceStack8",8), ("TerraceRow7",7)):
            with self.assertRaises(ValueError):
                measure([["HBoxContainer",variant,size,False]],True)

    def test_control_and_migration_have_separate_defaults(self):
        original = [["HBoxContainer","",10,False]]
        self.assertEqual(measure(original,False),(1,0,0,1,0))
        with self.assertRaises(ValueError):
            measure(original,True)

    def test_local_overrides_are_not_credited_to_a_theme(self):
        rows = [["HBoxContainer","TerraceRow0",0,False],
                ["HBoxContainer","TerraceRow4",4,True],
                ["VBoxContainer","",12,False],
                ["VBoxContainer","",-5,True]]
        self.assertEqual(measure(rows,True),(4,1,2,1,1))
