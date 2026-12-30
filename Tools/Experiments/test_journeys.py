import unittest

import numpy as np

from citysim.journeys.model import DEFAULT, probability, scale
from citysim.journeys.runner import training
from citysim.journeys.study import code, study


class JourneyTests(unittest.TestCase):
    def test_choice(self):
        x = np.array(
            [[5, 10, 5, 20, 1, 1, 1], [5, 10, 15, 20, 1, 1, 1], [5, 0, 0, 0, 0, 0, 0]]
        )
        a, b, c = probability(x, DEFAULT)
        self.assertGreater(a, b)
        self.assertEqual(c, 0)
        self.assertEqual(scale([1, 2], [-1, -2]), 0)
        self.assertAlmostEqual(scale([1, 2], [0.5, 1]), 0.5)

    def test_holdout(self):
        self.assertIsNone(study(blind=True)["results"])
        d = study()
        run = d["run"]
        self.assertEqual(run["code"], code())
        prior = {r["group"] for r, _ in training()} | set(run["excluded"])
        groups = {r["group"] for r in run["rows"]}
        self.assertFalse(prior & groups)
        self.assertEqual(len(groups), len(run["rows"]))
        for r in run["rows"]:
            self.assertFalse(groups.intersection(r.get("controls", {})))
            if "trips" in r:
                t = r["trips"]
                for s in [t["before"], t["after"]]:
                    self.assertLessEqual(s["onLine"], s["served"])
                    self.assertLessEqual(t["both"], s["served"])
                    self.assertLessEqual(s["served"], t["n"])
        stats = d["results"]["primary"]
        self.assertEqual(stats["n"], 25)
        self.assertAlmostEqual(stats["mae"]["choiceFit"] * 100, 25.59, places=2)
        self.assertEqual(stats["wins"], 11)
