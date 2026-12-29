import csv
from html.parser import HTMLParser
import unittest

from phase9_contact import INDEX, TEMPLATE, sheet


class Links(HTMLParser):
    def __init__(self):
        super().__init__()
        self.images = []
        self.links = []

    def handle_starttag(self, tag, attrs):
        values = dict(attrs)
        if tag == 'img' and 'src' in values:
            self.images.append(values['src'])
        if tag == 'a' and 'href' in values:
            self.links.append(values['href'])


class ContactSheet(unittest.TestCase):
    def setUp(self):
        with INDEX.open(encoding="utf-8") as file:
            self.rows = list(csv.DictReader(file))
        self.template = TEMPLATE.read_text(encoding="utf-8")

    def test_only_local_links_and_raw_png(self):
        parser = Links()
        parser.feed(sheet(self.rows, self.template))
        expected = ["frames/" + row["frame"] + ".png" for row in self.rows]
        self.assertEqual(expected, parser.images)
        self.assertEqual(expected + ["index.csv"], parser.links)
        for row in self.rows:
            self.assertTrue((INDEX.parent / ("PHASE_9_" + row['report'] + ".md")).is_file())

    def test_reject_incomplete_swapped_or_repeated_frames(self):
        for rows in [self.rows[:1], self.rows[1::-1], [self.rows[0], dict(self.rows[1], sha256=self.rows[0]['sha256'])]]:
            with self.assertRaises(ValueError):
                sheet(rows, self.template)

    def test_metadata_is_literal_and_unregistered_trial_is_named(self):
        pair = [dict(row, title="<img>", registered="") for row in self.rows[:2]]
        html = sheet(pair, self.template)
        self.assertIn("&lt;img&gt;", html)
        self.assertEqual(2, html.count("пробный кадр"))
        self.assertNotIn("<img>", html)
