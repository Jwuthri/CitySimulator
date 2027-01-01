"""Forecast invariants, including the geographic split and complete-route replay."""

import json
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from types import SimpleNamespace
from unittest.mock import patch

import numpy as np
from scipy.sparse import csr_matrix

from citysim.gtfs.census import digest
from citysim.streets.calibration import network_fit as fit
from citysim.streets.calibration.profile import resample
from citysim.streets.queues import load


class NetworkFit(unittest.TestCase):
    def test_no_future_or_reserved_labels(self):
        def row(edge, split, value):
            return {
                "edge": edge,
                "split": split,
                "reserved": edge == 1,
                "department": "75",
                "observed": value,
                "start": 7,
                "jam": 0,
            }

        rows = [
            row(0, "train", 10),
            row(0, "future", 200),
            row(1, "unused", 30),
            row(1, "test", 300),
        ]
        with patch.object(
            fit, "readings", return_value=[row(1, "unused", 50), row(0, "train", 20)]
        ):
            _, _, _, y, risk = fit.samples(rows, [0, 1], False)
            self.assertEqual(y[1], 15)
            self.assertTrue(np.isnan(y[6]) and np.isnan(risk[6]))
            self.assertEqual(fit.samples(rows, [0, 1], True)[3][6], 40)
            with self.assertRaises(ValueError):
                fit.samples(rows + [dict(rows[0], edge=1)], [0, 1], False)
        self.assertLess(max(fit.PRIOR), "2026-11-24")
        self.assertGreater(min(fit.LATER), "2026-12-01")

    def test_discharge_across_hour_and_suburban_end(self):
        # A shared route crosses the city counter just before 07:00.
        # Its second group queues into the next hour.
        trace = (np.array([0, 1]), np.array([0, 2]), np.empty(4, int), np.empty(4, int))
        load(
            np.array([0, 1]),
            np.array([0, 2]),
            np.array([0, 0]),
            np.array([25197, 25197]),
            np.array([1, 2]),
            np.array([10.0, 1.0]),
            np.array([-1.0, -1.0]),
            5,
            80.0,
            2,
            trace=trace,
        )
        np.testing.assert_array_equal(trace[1], [2, 4])
        t = SimpleNamespace(ids=[0, 0], ptr=[0, 2, 4], visits=trace[2], clock=trace[3])
        a = fit.matrix(t, np.array([True, False])).toarray()
        np.testing.assert_array_equal(a[[0, 1, 5]], [[1, 0], [0, 1], [1, 1]])
        t.clock[-1] = 36000
        self.assertEqual(fit.matrix(t, np.array([True, False]))[5, 1], 0)

    def test_unmonitored_route_retained(self):
        a = csr_matrix([[1.0, 0.0, 1.0], [0.0, 0.0, 1.0]])
        ix = fit.balance(a, np.array([10000.0, 10000.0]), 1, 5)
        np.testing.assert_array_equal(np.bincount(ix), [2, 1, 8])
        np.testing.assert_array_equal(ix, fit.balance(a, np.array([10000.0, 10000.0]), 1, 5))

    def test_profile_cannot_resample_passenger_probe(self):
        with TemporaryDirectory() as folder:
            path = Path(folder) / "spatial.json"
            file = path.parent / "forecast/spatial.npz"
            file.parent.mkdir()
            rows = np.array([5, 7])
            times = np.array([19000, 20100])
            np.savez(file, ix=[0, 0, 1], ids=[5, 5, 7], depart=[19000, 18950, 20100])
            cfg = {"assignment": "spatial", "assignment_hash": digest(file)}
            result = resample(path, cfg, rows, times)
            np.testing.assert_array_equal(result[0], [5, 5, 7])
            np.savez(file, ix=[2], ids=[9], depart=[19000])
            with self.assertRaises(ValueError):
                resample(path, cfg, rows, times)
            cfg["assignment_hash"] = digest(file)
            with self.assertRaises(ValueError):
                resample(path, cfg, rows, times)

    def test_saved_replay(self):
        path = fit.WORK / "report.json"
        if not path.exists():
            self.skipTest("Run the traffic forecast first")
        report = json.loads(path.read_text())
        for name, view in report["views"].items():
            self.assertEqual(view["omitted"], 0)
            city = [x for s in view["sites"] if s["department"] == "75" for x in s["rows"]]
            self.assertEqual(len(city), view["paris"]["baseline"]["n"])
            if name.endswith("original"):
                self.assertAlmostEqual(
                    view["paris"]["baseline"]["wape"], report["previous"]["paris"]["local"]["wape"]
                )
            else:
                self.assertEqual({x["day"] for x in city}, set(fit.LATER))
            if name.startswith("spatial"):
                self.assertNotIn("mean", view)
            for side in ("baseline", "local"):
                err = sum(abs(x[side] - x["observed"]) for x in city) / sum(
                    x["observed"] for x in city
                )
                self.assertAlmostEqual(err, view["paris"][side]["wape"])
            self.assertTrue(all(x["local"] % 5 == 0 for x in city))
