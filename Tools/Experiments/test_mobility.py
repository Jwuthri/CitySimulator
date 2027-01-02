"""Driver behaviour and isolation of the Paris player forecast."""

import csv
import json
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

import numpy as np

from citysim.streets.calibration import driver_choice, mobility, road_validation


class DriverTests(unittest.TestCase):
    def test_no_capacity_or_long_walk(self):
        work = np.array([[0, 0], [20, 10], [80, 10], [800, 0]])
        capacity = np.array([1, 1])
        parking = np.array([[0, 0], [50, 0]])
        a = driver_choice.park(work, parking, capacity, np.random.default_rng(12))
        self.assertEqual(a[-1], -1)
        self.assertEqual(sorted(a), [-1, -1, 0, 1])
        np.testing.assert_array_equal(capacity, [1, 1])

    def test_one_representative_per_matching_trip(self):
        d = SimpleNamespace(row=np.array([0, 0, 1]), ptr=np.arange(3), path=np.array([9, 8]))
        choices = SimpleNamespace(
            original=np.arange(3),
            depart=np.array([10, 10, 17]),
            parked=np.array([True, True, False]),
            ptr=np.arange(4),
            path=np.array([7, 6, 5]),
        )
        ids = np.array([0, 1])
        routes, parked = mobility.alternatives(d, ids, np.array([10, 17]), choices)
        np.testing.assert_array_equal(routes, [2, 4])
        np.testing.assert_array_equal(parked, [True, False])
        np.testing.assert_array_equal(ids, [0, 1])

    def test_respects_turns_and_access(self):
        r = SimpleNamespace(
            src=np.arange(3), dst=np.arange(1, 4), lanes=np.ones(3), bus=np.zeros(3)
        )
        c = SimpleNamespace(
            zone=np.array([1]),
            blocked=np.array([], int),
            inside=np.array([True, False, False, False]),
        )
        args = (r, c, np.arange(3), np.array([0, 3]))
        with (
            patch.object(
                driver_choice, "turns", return_value=(np.array([0, 1, 1, 1]), np.array([1]))
            ),
            self.assertRaises(ValueError),
        ):
            driver_choice.validate(*args)
        with patch.object(
            driver_choice, "turns", return_value=(np.zeros(4, int), np.array([], int))
        ):
            self.assertEqual(driver_choice.validate(*args), 2)
            c.inside[0] = False
            with self.assertRaises(ValueError):
                driver_choice.validate(*args)
            c.inside[0] = True
            c.blocked = np.array([0])
            with self.assertRaises(ValueError):
                driver_choice.validate(*args)

    def test_no_history_in_player_export(self):
        model = SimpleNamespace(
            edges=np.array([8]), flow=np.arange(5)[None, :], delay=np.zeros((1, 5))
        )
        row = {"site": "P15", "edge": 8, "department": "75", "reserved": True}
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "forecast.csv"
            mobility.export_forecast([dict(row, observed=9999, jam=1, occupation=20)], model, path)
            before = path.read_bytes()
            mobility.export_forecast([row], model, path)
            self.assertEqual(before, path.read_bytes())
            with path.open() as f:
                reader = csv.reader(f)
                self.assertEqual(next(reader), ["arc", "hour", "vehicles", "delay_seconds"])
                self.assertEqual([int(x[2]) for x in reader], list(range(5)))

    def test_carpool_filter_and_deduplication(self):
        row = [""] * 26
        for i, value in [
            (1, "test"),
            (3, "2026-11-12"),
            (4, "07:22:10"),
            (5, "2.3"),
            (6, "48.9"),
            (8, "75"),
            (15, "2.2"),
            (16, "48.8"),
            (18, "92"),
            (25, "26"),
        ]:
            row[i] = value
        self.assertEqual(len(list(road_validation.journeys([row, row]))), 1)
        row[3] = "2026-11-15"
        self.assertFalse(list(road_validation.journeys([row])))

    @unittest.skipUnless((mobility.OUT / "summary.json").exists(), "No local driver report")
    def test_matched_periods_and_cold_targets(self):
        summary = json.loads((mobility.OUT / "summary.json").read_text())
        with np.load(mobility.OUT / "features.npz") as x:
            self.assertFalse(np.isfinite(x["y"][x["reserved"]]).any())
        for score in summary["scores"].values():
            self.assertEqual(
                list(score), ["spatial-original", "spatial-later", "wednesday", "thursday"]
            )
            for name, v in score.items():
                self.assertEqual(
                    v["observations"], summary["scores"]["control"][name]["observations"]
                )
