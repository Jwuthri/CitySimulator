"""Check the measurement and route assumptions of the street error audit."""

import json
import unittest
from types import SimpleNamespace
from unittest.mock import patch

import numpy as np

from citysim.streets.calibration import approaches
from citysim.streets.calibration import diagnosis as audit
from citysim.streets.calibration.accessibility import load_paths


def site(key, *errors):
    rows = [
        {"observed": 100, "prior": 90, "assigned": 105, "local": 100 + value} for value in errors
    ]
    return {"id": key, "rows": rows}


class DiagnosisTests(unittest.TestCase):
    def test_cancellation_across_hours_and_streets(self):
        summary = audit.breakdown([site("A", 50, -10), site("B", -40)])
        self.assertEqual(summary["bias"], 0)
        self.assertAlmostEqual(summary["wape"], 100 / 300)
        self.assertAlmostEqual(summary["over"], 40 / 300)
        self.assertAlmostEqual(summary["under"], 40 / 300)
        self.assertAlmostEqual(summary["shared"], 20 / 100)
        self.assertAlmostEqual(summary["timing"], 20 / 300)
        self.assertAlmostEqual(summary["estimate"], 0.1)
        self.assertAlmostEqual(summary["assignment"], 0.05)
        self.assertEqual(audit.breakdown([site("C", 0)])["top20"], 0)
        with self.assertRaises(ValueError):
            audit.breakdown([])

    def test_matching_by_id_with_missing_dates(self):
        a = [site("A", 40, -10), site("B", -50), site("C", 10)]
        b = [site("B", 12), site("D", -50), site("A", 1)]
        self.assertEqual(audit.stability(a, b), {"common": 2, "same": 1})

    def test_paths_do_not_reverse_or_take_prohibited_turns(self):
        r = SimpleNamespace(
            src=np.array([0, 1, 1, 1]), dst=np.array([1, 0, 2, 3]), node=np.arange(4)
        )
        bans = np.array([0, 1, 1, 1, 1]), np.array([2])
        with patch("citysim.streets.routing.turns", return_value=bans):
            a, b = approaches.transitions(r, np.arange(4))
        self.assertEqual(list(zip(a, b)), [(0, 3)])

    def test_directed_tree_counts_downstream_destinations(self):
        # 0 -> 1 -> 2 with node 3 disconnected. Exclude the origin.
        args = (
            np.array([0, 1, 2, 2, 2]),
            np.array([1, 2]),
            np.ones(2),
            np.array([0]),
            np.array([20.0, 30.0, 50.0, 100.0]),
            42,
        )
        flow = load_paths(*args)
        np.testing.assert_array_equal(flow, load_paths(*args))
        np.testing.assert_array_equal(flow[:, 2], [0, 80, 50, 0])
        self.assertTrue(np.all(np.diff(flow[1]) > 0))

    @unittest.skipUnless((audit.CHECK / "summary.json").exists(), "No local diagnostic report")
    def test_same_holdout_and_fresh_dates(self):
        summary = json.loads((audit.CHECK / "summary.json").read_text())
        development = {*audit.DAYS, *audit.network_fit.PRIOR, *audit.network_fit.LATER}
        self.assertFalse(development.intersection(summary["sources"]))
        self.assertEqual(set(summary["sources"]), set(audit.WEDNESDAYS))
        report = json.loads((audit.FOLDER / "report.json").read_text())
        for key, period in report["operations"].items():
            s = summary["periods"][key]
            self.assertAlmostEqual(s["wape"], period["urban"]["local"]["wape"])
            self.assertAlmostEqual(s["wape"], s["scores"]["operations"])
            self.assertAlmostEqual(s["wape"], s["over"] + s["under"] + s["timing"])
