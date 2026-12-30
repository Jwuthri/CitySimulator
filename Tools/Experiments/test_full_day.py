import unittest
from types import SimpleNamespace

import numpy as np

from citysim.full_day.behavior import features
from citysim.full_day.paths import disruptions
from citysim.full_day.study import code, study, summary
from citysim.journeys import study as commute


class FullDayTests(unittest.TestCase):
    def test_closure_and_reopening(self):
        graph = np.zeros((2, 8), dtype="i4")
        graph[:, 2:4] = [[1, 0], [0, 1]]
        n = SimpleNamespace(
            stops=[{"name": "Concorde"}, {"name": "Louvre"}],
            routes=[{"mode": "metro", "name": "1"}],
        )
        self.assertEqual(disruptions(graph, n, "2024-09-02"), 0)
        self.assertEqual(disruptions(graph, n, "2024-06-18"), 2)
        np.testing.assert_array_equal(graph[:, 6], [2, 1])
        self.assertEqual(disruptions(graph, n, "2024-06-18"), 0)

    def test_alternatives(self):
        paths = np.zeros((3, 2, 7))
        paths[0, :, 4] = 1
        paths[0, 1, 1] = 8
        paths[1, 0, 4] = 1
        pop = {
            "origin": np.zeros((3, 2)),
            "dest": np.ones((3, 2)),
            "time": np.array([0, 3600, 86399]),
            "kind": np.array([0, 1, 2]),
        }
        _, weights = features(pop, np.arange(3), paths)
        self.assertGreater(weights[0, 0], weights[0, 1])
        np.testing.assert_allclose(weights.sum(axis=1), [1, 1, 0])

    def test_holdout(self):
        d = study()
        self.assertEqual(code(), d["run"]["code"])
        self.assertIsNone(study(blind=True)["results"])
        rows = d["run"]["rows"]
        used = {r["group"] for r in commute.study(blind=True)["run"]["rows"]}
        self.assertFalse(used.intersection(r["group"] for r in rows))
        self.assertFalse(
            {r["group"] for r in rows}.intersection(
                k for r in rows for k in r.get("controls", {})
            )
        )
        self.assertEqual(summary([]), {"n": 0})
        stats = d["results"]["groups"]
        self.assertEqual(stats["primary"]["n"], 33)
        self.assertEqual(stats["verified"]["n"], 2)
        self.assertAlmostEqual(stats["primary"]["gain"] * 100, 2.32526, 4)
        hourly = d["run"]["population"]["hourly"]
        self.assertEqual(len(hourly), 24)
        self.assertTrue(all(sum(hour) > 0 for hour in hourly))
        for r in rows:
            if "day" in r:
                for k in ["before", "after"]:
                    v = r["day"][k]
                    self.assertAlmostEqual(sum(v["byHour"]), v["users"])
                    self.assertAlmostEqual(sum(v["byPurpose"]), v["users"])
                    self.assertLessEqual(v["alternatives"], v["reachable"])
