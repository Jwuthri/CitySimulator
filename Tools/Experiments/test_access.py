"""Units and locked comparisons for feeder, economic and trip generation experiments."""

import json
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

import numpy as np

from citysim.access import GATES, MODELS, REFERENCE, TARGETS
from citysim.access.audit import summary
from citysim.access.choice import parking
from citysim.access.economy import BASE, budget, panel
from citysim.access.indicators import series
from citysim.access.latent import latent
from citysim.access.network import feeders
from citysim.access.report import export, page
from citysim.access.routing import departures, feeder_options
from citysim.access.score import evaluate, score, study
from citysim.access.streets import graph
from citysim.access.tickets import read
from citysim.line11.forecast import seal


def bus(time=600, blocked=0):
    # Three boarding stops with a transfer at the end of a two-link ride.
    pos = np.array([[0.0, 0.0], [800, 0], [1600, 0], [2400, 0]])
    g = np.array(
        [
            [time, time + 120, 0, 1, 5, 1, blocked, 0],
            [time + 120, time + 240, 1, 2, 5, 1, 0, 1],
            [time + 240, time + 360, 2, 3, 6, 1, 0, 3],
        ]
    )
    return feeders(g, pos, SimpleNamespace(xy=pos[2:]), {1: "Local"})


class StationAccessTest(unittest.TestCase):
    def test_same_vehicle_feeders(self):
        a, b, _ = departures(bus(), np.array([[0.0, 0.0]]), np.array([9]))
        self.assertEqual(set(a[np.isfinite(b)]), {0})
        self.assertAlmostEqual(min(b[0]), 6.5)
        for stop, minute in [(bus(), 11), (bus(blocked=1), 9)]:
            self.assertFalse(
                np.isfinite(
                    departures(stop, np.array([[0.0, 0.0]]), np.array([minute]))[1]
                ).any()
            )

    def test_two_directions(self):
        home = np.array([[0.0, 0.0]])
        for reverse, expected in [(bus(), True), (bus(5000), False)]:
            _, out, back, _ = feeder_options(
                (bus(), reverse), home, np.array([9]), np.array([1791])
            )
            self.assertEqual(np.isfinite(out + back).any(), expected)

    def test_parallel_edges_and_directions(self):
        g = graph(
            np.array([0, 0, 1]),
            np.array([1, 1, 2]),
            np.array([10, 5, 3]),
            3,
            np.ones(3, bool),
        )
        self.assertEqual(g[0, 1], 5)
        self.assertEqual(g[1, 0], 0)

    def test_capacity_across_weighted_people(self):
        scale = parking(
            np.array([0, 0, 0, 1]),
            np.array([2, 2, 0, 2]),
            np.array([60.0, 120.0, 10.0, 5.0]),
            np.array([90.0, 0.0]),
        )
        np.testing.assert_allclose(scale, [0.5, 0.5, 1.0, 0.0])

    def test_latent_trips_need_a_gain(self):
        p = {
            "person": np.repeat(np.arange(3), 2),
            "home": np.zeros((3, 2)),
            "destination": np.full((6, 2), 4000),
            "cars": np.zeros(3),
            "mass": np.full(3, 20),
        }
        routes = {
            k: SimpleNamespace(minutes=np.array(v))
            for k, v in [("prior", [30, 25, np.inf]), ("feeder", [10, 25, np.inf])]
        }
        new = latent(p, routes, None)
        self.assertGreater(new[0], 0)
        self.assertTrue((new <= 6.6 + 1e-8).all())
        self.assertEqual(new[1:].sum(), 0)
        np.testing.assert_array_equal(
            latent(p, routes, None, elasticity=0), np.zeros(3)
        )


class EconomyTest(unittest.TestCase):
    def test_budgets_and_exposure(self):
        base = panel()
        now = panel(BASE / "economy2026.json")["values"]

        def available(exposure=0, **prices):
            return budget(
                np.array([1800]),
                np.array([0.2]),
                np.array([0.4]),
                base,
                {**now, **prices},
                exposure,
            )[0][0]

        self.assertLess(available(rent=150), available())
        self.assertGreater(available(wage=2300), available())
        self.assertEqual(available(cac=100), available())
        self.assertLess(available(1, cac=100), available(1))
        for args in [
            {"fuel": -1},
            {"unemployment": 100},
            {"exposure": -1},
            {"energy": np.nan},
        ]:
            with self.assertRaises(ValueError):
                available(**args)

    def test_no_imputation_at_end_of_unemployment_series(self):
        data = {
            "id": ["geo", "time"],
            "size": [1, 2],
            "dimension": {
                "time": {"category": {"index": {"2026-10": 0, "2026-11": 1}}}
            },
            "value": {"0": 8.3},
        }
        self.assertEqual(series("unemployment", json.dumps(data)), {"2026-10": 8.3})
        data["size"][0] = 2
        with self.assertRaises(ValueError):
            series("unemployment", json.dumps(data))

    def test_scenarios(self):
        v = study(REFERENCE)["scenarios"]
        self.assertEqual(v["current"]["month"], "2026-10")
        cases = v["cases"]
        self.assertLess(cases["rent"]["pockets"][1], cases["today"]["pockets"][1])
        self.assertEqual(cases["exposed"]["exposure"], cases["market"]["exposure"])
        self.assertLess(cases["market"]["pockets"][1], cases["exposed"]["pockets"][1])
        for case in cases.values():
            self.assertGreaterEqual(min(case["info"]["modes"]), 0)


class AccessStudyTest(unittest.TestCase):
    def test_frozen_protocol(self):
        d = study(REFERENCE)
        self.assertTrue(d["matches"])
        self.assertEqual(d["run"]["economy"]["month"], "2016-10")
        self.assertTrue(TARGETS.keys().isdisjoint(d["run"]["controls"]))
        self.assertEqual(len(d["run"]["controls"]), 499)
        self.assertNotIn("access/economy2026.json", d["run"]["code"])
        for year, s in d["scores"]["scores"].items():
            for model in MODELS:
                k = sum(
                    abs(s["actual"][key] - d["run"]["stations"][key][model]["point"])
                    for key in GATES
                )
                expected = k / sum(s["actual"][key] for key in GATES)
                self.assertAlmostEqual(expected, s["metrics"]["t11"][model]["wape"])
            self.assertIn(year, ["2017", "2018"])

    def test_no_reveal_before_verification(self):
        run = study(REFERENCE)["run"]
        with tempfile.TemporaryDirectory() as d:
            trial = Path(d) / "trial"
            run["controls"]["M69884"] = 1
            seal(trial, run)
            with patch("citysim.access.score.fetch") as load:
                with self.assertRaises(ValueError):
                    score(trial)
                load.assert_not_called()
        with self.assertRaises(ValueError):
            read(Path("ferre-2018.zip"), 2018, training=True)

    def test_minimum_dates(self):
        data = study(REFERENCE)
        obs = data["scores"]["observations"]
        samples = obs["2018"]["S72396"]["values"]
        samples[:3] = [None] * 3
        with self.assertRaises(ValueError):
            evaluate(data["run"], obs)

    def test_blind_dashboard(self):
        data = study(REFERENCE, True)
        self.assertIsNone(data["scores"])
        self.assertIsNone(data["scenarios"])
        self.assertIsNone(data["audit"])
        self.assertNotIn("ferre-2018.zip", page(REFERENCE, True))
        with tempfile.TemporaryDirectory() as d:
            root = Path(d) / "run"
            seal(root, data["run"])
            export(root, True)
            self.assertNotIn("observed", (root / "predictions.csv").read_text())

    def test_sensitivity_retains_low_counts(self):
        d = study(REFERENCE)
        result = summary(
            d["run"],
            {k: {"2018-10-01": 1, "2018-10-02": 500, "2018-10-03": 900} for k in GATES},
        )
        self.assertEqual(result["days"], 3)
        self.assertEqual(result["mean"]["actual"]["S72396"], 467)
        self.assertEqual(d["audit"]["periods"]["2018"]["days"], 78)
