"""Check demand controls, boarding behavior and the blind extension study."""

import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import numpy as np
from citysim.benchmark.network import CENTER
from citysim.history import GATES, MODELS, REFERENCE
from citysim.history.calibration import allocate, balance, folds
from citysim.history.demand import CARS, POPULATION, TRIPS, vehicles
from citysim.history.report import export, page
from citysim.history.score import compare, score, station, study, verify
from citysim.line11.forecast import seal


class BehavioralTest(unittest.TestCase):
    def test_fit_daily_modes(self):
        # Two members per household, stay-at-home households included.
        pattern = np.array([[], [0] * 12, [1] * 2, [2] * 12, [3, 4] * 6], dtype=object)
        legs = list(pattern) * 3
        n = len(legs) * 2
        people = np.repeat(np.arange(len(legs)) * 2, [len(x) for x in legs])
        p = {
            "mode": np.array([mode for block in legs for mode in block]),
            "mass": np.repeat(POPULATION / 10, 10),
            "region": np.repeat(np.arange(3), 10),
            "person": people,
            "household": np.arange(n) // 2 * 2,
        }
        mass, stats = balance(p)
        self.assertTrue((mass > 0).all())
        np.testing.assert_allclose(mass[::2], mass[1::2])
        np.testing.assert_allclose(mass.reshape(3, 10).sum(1), POPULATION)
        np.testing.assert_allclose([r["after"] for r in stats], TRIPS, rtol=1e-6)

    def test_vehicle_targets(self):
        n = 6000
        p = {
            "region": np.repeat(np.arange(3), 2000),
            "age": np.ones(n),
            "cars": np.ones(n),
            "household": np.arange(n) // 2 * 2,
        }
        cars = vehicles(p, 9)
        np.testing.assert_array_equal(cars[::2], cars[1::2])
        for r in range(3):
            np.testing.assert_allclose(
                np.bincount(cars[p["region"] == r]) / 2000, CARS[r]
            )

    def test_board_once(self):
        options = {
            "onward": np.array([[1, 3, np.inf], [np.inf, 1, np.inf]]),
            "access": np.array([[2, 1, 0], [0, 1, 1]]),
            "wait": np.zeros((2, 3)),
            "cells": np.array([[0, 240, 480], [0, 240, 480]]),
            "mass": np.array([20, 40]),
            "gates": 3,
        }
        for multiplier, expected in [(1, [20, 40, 0]), (3, [0, 60, 0])]:
            result = allocate(options, multiplier, 1, 0)
            np.testing.assert_array_equal(result.sum((1, 2)), expected)
        result = allocate(options, 1, 1, 4)
        self.assertAlmostEqual(result.sum(), 60)
        self.assertTrue(0 < result[0].sum() < 20)
        self.assertEqual(result[2].sum(), 0)

    def test_spatial_split(self):
        radians = np.arange(0.1, 6.28, 0.05)
        labels = folds(CENTER + np.column_stack((np.sin(radians), np.cos(radians))))
        np.testing.assert_array_equal(np.unique(labels), np.arange(5))
        self.assertTrue((np.diff(labels) >= 0).all())


class HistoryTest(unittest.TestCase):
    def test_frozen_study(self):
        data = study(REFERENCE)
        self.assertTrue(data["matches"])
        run = data["run"]
        self.assertTrue(GATES.keys().isdisjoint(run["controls"]))
        self.assertFalse(any("ferre-" in k for k in run["sources"]))
        cal = run["calibration"]
        self.assertEqual(sum(cal["folds"]), 300)
        self.assertEqual(
            min(cal["trials"], key=lambda r: r["loss"])["params"], cal["parameters"]
        )
        np.testing.assert_allclose(
            [r["after"] for r in cal["regions"]], TRIPS, rtol=1e-6
        )
        for year, s in data["result"]["scores"].items():
            self.assertIn(year, ["2015", "2016"])
            for model in MODELS:
                wape = sum(
                    abs(r[model]["point"] - r["actual"]) for r in s["rows"].values()
                ) / sum(r["actual"] for r in s["rows"].values())
                self.assertAlmostEqual(wape, s["metrics"][model]["wape"])

    def test_historical_id_reuse(self):
        self.assertEqual(station("71697", "121", "BUZENVAL")[0], "M479928")
        self.assertEqual(station("71686", "44", "AVRON")[0], "M71697")
        with self.assertRaises(ValueError):
            station("71697", "123", "UNKNOWN")
        with self.assertRaises(ValueError):
            station("74041", "1134", "M. MONTROUGE")

    def test_stable_controls_and_denominators(self):
        data = study(REFERENCE)
        for y, s in data["result"]["scores"].items():
            stable = data["result"]["stable"][y]
            self.assertEqual(s["count"] - stable["count"], 14)
            self.assertLess(abs(s["improvementPP"] - stable["improvementPP"]), 0.1)
            for key, row in s["rows"].items():
                obs = data["result"]["observations"][y]["stations"][key]
                self.assertAlmostEqual(
                    row["actual"], obs["total"] / obs["days"] * 1e5 / s["observed"]
                )
                for m in MODELS:
                    v = data["run"]["stations"][key][m]["annual"]
                    self.assertAlmostEqual(row[m]["point"], v * 1e5 / s["base"])

    def test_coverage(self):
        data = study(REFERENCE)
        obs = data["result"]["observations"]
        obs["2015"]["stations"][next(iter(GATES))]["days"] = 1
        with self.assertRaises(ValueError):
            compare(data["run"], obs)

    def test_guard(self):
        data = study(REFERENCE)
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "trial"
            run = data["run"]
            run["controls"][next(iter(GATES))] = {}
            seal(root, run)
            with patch("citysim.history.score.fetch") as fetch:
                with self.assertRaises(ValueError):
                    score(root)
                fetch.assert_not_called()
            with (root / "forecast.json").open("a") as f:
                f.write(" ")
            with self.assertRaises(ValueError):
                verify(root)

    def test_blind_report_and_mismatch(self):
        data = study(REFERENCE)
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "trial"
            seal(root, data["run"])
            data["result"]["scores"]["2015"]["count"] += 1
            (root / "outcomes.json").write_text(json.dumps(data["result"]))
            with self.assertRaises(ValueError):
                study(root)
            self.assertIsNone(study(root, True)["result"])
            export(root, True)
            self.assertNotIn(
                "observed_per_100k", (root / "predictions.csv").read_text()
            )
            self.assertNotIn("ferre-2015.zip", page(root, True))
