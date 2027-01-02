"""Offline checks for the bundled street maintenance profile and importer."""
from datetime import date
import json
import sys
import unittest
from unittest.mock import Mock, patch

from Maps import paris_upkeep as upkeep


class UpkeepChecks(unittest.TestCase):
    def test_dates(self):
        self.assertEqual(upkeep.bounds("2026-Q4"), (date(2026, 10, 1), date(2027, 1, 1)))
        self.assertEqual(upkeep.bounds("2024-Q1"), (date(2024, 1, 1), date(2024, 4, 1)))
        with self.assertRaises(ValueError):
            upkeep.bounds("2026-Q5")

    def test_unpublished_days(self):
        requests = Mock()
        requests.Session.return_value.headers = {}
        get = requests.Session.return_value.get
        get.return_value.json.return_value = dict(results=[dict(datedecl="2026-09-30")])
        with patch.dict(sys.modules, requests=requests), self.assertRaisesRegex(ValueError, "delay"):
            upkeep.fetch("2026-Q3")
        self.assertEqual(get.call_count, 1)

    def test_projection(self):
        self.assertEqual(upkeep.cell(48.859, 2.326), 136)
        self.assertEqual(upkeep.cell(48.858, 2.325), 119)
        self.assertIsNone(upkeep.cell(48.95, 2.326))
        with self.assertRaises(ValueError):
            upkeep.cell(float("nan"), 2.326)

    def test_counts_and_suppression(self):
        # Exactly 20 in the centre, 15 to the south-west, 5 off map, 5 missing.
        points = ["48.859,2.326"] * 4 + ["48.858,2.325"] * 3 + ["48.95,2.326", ""]
        rows = [dict(type=k, geo_point_2d=p) for k in upkeep.GROUP for p in points]
        counts = dict.fromkeys(upkeep.GROUP, len(points))
        doc = upkeep.aggregate("2026-Q3", rows, counts)
        self.assertEqual((doc["records"], doc["included"]), (45, 20))
        self.assertEqual(doc["cells"], [dict(index=136, cleaning=8, bulky=4, repairs=8)])
        with self.assertRaisesRegex(ValueError, "counts"):
            upkeep.aggregate("2026-Q3", rows[:-1], counts)

    def test_packaged(self):
        doc = json.loads(upkeep.OUTPUT.read_text(encoding="utf-8"))
        self.assertEqual(set(doc), set("version source edition days records included cells".split()))
        self.assertEqual(doc["version"], 1)
        self.assertEqual(doc["source"], upkeep.SOURCE)
        start, end = upkeep.bounds(doc["edition"])
        self.assertEqual(doc["days"], (end-start).days)
        cells = doc["cells"]
        self.assertTrue(170 <= len(cells) <= 256)
        previous = -1
        kinds = ("cleaning", "bulky", "repairs")
        for cell in cells:
            self.assertEqual(set(cell), {"index", *kinds})
            self.assertTrue(all(type(x) is int and x >= 0 for x in cell.values()))
            self.assertTrue(previous < cell["index"] < 256)
            previous = cell["index"]
            self.assertGreaterEqual(sum(cell[k] for k in kinds), 20)
        totals = [sum(c[k] for c in cells) for k in kinds]
        self.assertEqual(sum(totals), doc["included"])
        self.assertGreater(doc["records"], doc["included"])
        if doc["edition"] == "2026-Q3":
            self.assertEqual((len(cells), doc["records"]), (240, 240970))
            self.assertEqual(totals, [75579, 90284, 17082])


if __name__ == "__main__":
    unittest.main()
