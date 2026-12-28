"""Pricing, budget enforcement and independent extension study audits."""

import json
import unittest
from itertools import product
from math import ceil
from types import SimpleNamespace

import numpy as np

from citysim.investment.costs import LIMIT, SOURCES, TOP_UP, price, totals
from citysim.investment.design import (
    CORE,
    IDENTITY,
    caps,
    choose,
    pack,
    propose_round,
    scenarios,
    validate,
)
from citysim.investment.report import page
from citysim.investment.runner import ROOT
from citysim.investment.volumes import CALENDAR, annual, coverage, fleet
from citysim.planning import DATA
from citysim.planning.catalog import budget_of
from citysim.planning.metrics import training
from citysim.planning.viewer import command


class CostModel(unittest.TestCase):
    def setUp(self):
        self.days = {
            d: {
                "scheduled": {"km": 1000, "longest": 8.2, "fleet": 14},
                "extra": {"km": 90, "longest": 5, "fleet": 4},
            }
            for d in CALENDAR
        }

    def test_service_and_fleet(self):
        self.assertEqual(fleet([]), 0)
        # At the precise end of a turnaround, a vehicle can be reused.
        self.assertEqual(fleet([(0, 100), (700, 900)]), 2)
        self.assertEqual(fleet([(0, 100), (699, 900)]), 3)
        self.days["2027-01-10"]["extra"]["km"] = 0
        self.assertEqual(annual(self.days, "frequency")["km"], 90 * 313)
        self.assertEqual(annual(self.days, "capacity")["km"], 365000)

    def test_partial_service_days(self):
        routes = np.array([0] * 100 + [1])
        network = SimpleNamespace(
            routes=[{"mode": "bus"}, {"mode": "train"}],
            route_key={"A": 0, "B": 1},
            _trips={"route": routes},
            _active=lambda d: (
                np.arange(101) < {"2027-01-23": 4, "2027-01-22": 100}.get(d, 101)
            ),
        )
        for d in ("2027-01-22", "2027-01-23"):
            with self.assertRaisesRegex(ValueError, "Incomplete GTFS"):
                coverage(network, ["A", "B"], [{"date": d}])
        day = "2027-01-16"
        self.assertEqual(
            coverage(network, ["A", "B"], [{"date": day}])[day]["reference"],
            "2027-01-09",
        )

    def test_price_basis(self):
        bus = {"id": "a", "route": "A", "mode": "bus", "kind": "capacity", "cost": 24}
        capacity = price(bus, self.days)
        extra = price(dict(bus, kind="frequency"), self.days)
        self.assertEqual(capacity["capex"], round(14 * 520000 / 1.2 * 100 / 88.01))
        self.assertEqual(extra["capex"], round(4 * 350000 / 1.2 * 100 / 88.01))
        self.assertEqual(extra["opex"], round(365 * 90 * 6.5 * 100 / 86.59))
        self.assertAlmostEqual(
            capacity["operating_rate"], extra["operating_rate"] * 0.15
        )
        priority = price(dict(bus, kind="priority"), self.days)
        self.assertEqual(priority["capex"], round(120200000 * 100 / 86.59))
        self.assertEqual(priority["opex"], round(200000 * 100 / 86.59))
        train = price(dict(bus, route="IDFM:C01731", mode="train"), self.days)
        self.assertEqual(train["units"], 11)
        self.assertEqual(train["opex"], round(365000 * 0.25 * 4.98 * 100 / 92.61))
        for p in [capacity, extra, priority, train]:
            self.assertEqual(p["cost"], p["capex"] + 5 * p["opex"])
            self.assertEqual(
                p["high"], ceil((120 * p["capex"] + 575 * p["opex"]) / 100)
            )
            self.assertTrue(set(p["sources"]) <= SOURCES.keys())
        with self.assertRaises(ValueError):
            price(dict(bus, mode="metro"), self.days)
        self.assertEqual(bus["cost"], 24)


class Portfolio(unittest.TestCase):
    def setUp(self):
        self.options = [
            {
                "id": str(x),
                "kind": ["capacity", "frequency"][x % 2],
                "route": str(x // 2),
                "cost": 4 + x % 3,
                "high": 6 + x % 4,
            }
            for x in range(12)
        ]

    def test_screen_matches_exhaustive(self):
        values = {p["id"]: i - 2 for i, p in enumerate(self.options)}
        for k in ["cost", "high"]:
            budget = 23
            best = pack(self.options, values, budget, k)
            brute = max(
                sum(values[p["id"]] for p in row if p)
                for row in product(
                    *[[None, *self.options[i : i + 2]] for i in range(0, 12, 2)]
                )
                if sum(p[k] for p in row if p) <= budget
            )
            self.assertEqual(sum(values[x] for x in best), brute)
        self.assertEqual(pack(self.options, values, 0), [])

    def test_dual_acquisition(self):
        trials = []
        library = {p["id"]: p for p in self.options}
        for j in range(1, 4):
            batch = propose_round(self.options, trials, j, 123, 31, 22)
            self.assertEqual(batch, propose_round(self.options, trials, j, 123, 31, 22))
            for p in batch:
                self.assertEqual(p["cost"], budget_of(p["ids"], library, 31))
                p.update(high=sum(library[i]["high"] for i in p["ids"]), score=p["id"])
                if p["pricing"] == "high":
                    self.assertLessEqual(p["high"], 22)
            trials.extend(batch)
        self.assertEqual({x["pricing"] for x in trials}, {"cost", "high"})
        self.assertEqual(len(trials), len({tuple(x["ids"]) for x in trials}))
        self.assertEqual([p["id"] for p in trials], list(range(1, len(trials) + 1)))

    def test_locked_choice_and_reserve(self):
        best = {
            "id": 1,
            "cost": 10,
            "high": 13,
            "score": 99,
            "validation": {"passes": True},
        }
        other = dict(best, id=2, cost=9, high=11, score=88)
        self.assertEqual(choose([best, other], 11, True), 2)
        self.assertEqual(choose([best, other], 11, False), 0)
        other["validation"] = {"passes": False}
        self.assertEqual(choose([best, other], 11, True), 0)
        self.assertEqual(
            caps({"cost": 348000000, "high": 400000000}), (TOP_UP, 100000000)
        )
        self.assertEqual(caps({"cost": LIMIT + 1, "high": LIMIT + 2}), (0, 0))

    def test_holdout(self):
        cases = scenarios(99810, 12)
        self.assertEqual(len({x["seed"] for x in cases}), len(cases))
        self.assertTrue(
            {x["date"] for x in cases[3:]}.isdisjoint(
                {x["date"] for x in cases[:3]}
                | {"2027-01-05", "2027-01-08", "2027-01-09"}
            )
        )
        results = {x["id"]: {"hours": 3, "paris": 1, "suburbs": 2} for x in cases}
        results["rain"]["paris"] = -1
        self.assertTrue(validate(results)["passes"])
        results["shock"]["suburbs"] = -1
        self.assertFalse(validate(results)["passes"])

    def test_viewer(self):
        for seed in (False, 0, None, "bad", 10000000):
            with self.assertRaises(ValueError):
                command(DATA, {"action": "invest", "seed": seed})
        self.assertNotIn("</script><attack>", page({"danger": "</script><attack>"}))


class SavedStudy(unittest.TestCase):
    def test_replay_audit(self):
        checked = 0
        for path in ROOT.glob("*/state.json"):
            s = json.loads(path.read_text())
            if s["status"] != "complete":
                continue
            checked += 1
            self.assertEqual(s["identity"], IDENTITY)
            lib = s["library"]
            core = s["core"]
            self.assertEqual(core["ids"], CORE)
            self.assertEqual(core["validation"], validate(core["results"]))
            for project in lib.values():
                self.assertEqual(
                    project, price(project, s["volumes"][project["route"]])
                )
            for obj in [core, *s["trials"]]:
                for k, value in totals(lib, obj["ids"]).items():
                    self.assertEqual(value, obj[k])
            final = []
            held = {c["id"] for c in s["cases"] if c["hold"]}
            for p in s["trials"]:
                self.assertEqual(
                    budget_of(CORE + p["ids"], lib, LIMIT), p["cost"] + core["cost"]
                )
                self.assertLessEqual(p["cost"], TOP_UP)
                self.assertAlmostEqual(training(p["results"])["score"], p["score"])
                if p["id"] in s["shortlist"]:
                    final.append(p)
                    self.assertEqual(set(p["combined"]), held)
                    for key in held:
                        a, b, c = (
                            core["results"][key],
                            p["results"][key],
                            p["combined"][key],
                        )
                        self.assertEqual(a["requests"], b["requests"])
                        self.assertEqual(a["unserved"][1], b["unserved"][0])
                        self.assertAlmostEqual(a["hours"] + b["hours"], c["hours"])
                    self.assertEqual(p["validation"], validate(p["results"]))
                    self.assertEqual(p["total_validation"], validate(p["combined"]))
                else:
                    self.assertTrue(held.isdisjoint(p["results"]))
            self.assertEqual(
                choose(final, s["high_cap"], core["validation"]["passes"]), s["chosen"]
            )
            self.assertEqual(
                s["completed"],
                len(s["screen"])
                + len(s["cases"])
                + 3 * len(s["trials"])
                + len(final) * len(held),
            )
        if not checked:
            self.skipTest("No completed local investment study")
