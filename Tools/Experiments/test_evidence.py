import json
import tempfile
import unittest
from pathlib import Path

import numpy as np
from citysim.evidence import REFERENCE, effects, openings, panel, registry, response, study


class Openings(unittest.TestCase):
    def test_lock_holds_no_count_and_results_replay(self):
        d = openings.study()
        record, _ = openings.load(openings.FOLDER)
        self.assertEqual(openings.code(), record["code"])
        self.assertFalse({r["group"] for r in record["trams"]} & openings.LINES.keys())
        self.assertTrue(all("taps" not in r and "observed" not in r for r in record["targets"]))
        self.assertEqual([r["line"] for r in d["rows"] if not r["observed"]], ["Cable C1"])
        self.assertAlmostEqual(d["results"]["error"]["blend"], 0.5095, places=3)
        self.assertAlmostEqual(d["results"]["error"]["direct"], 0.2546, places=3)

    def test_fit_recovers_known_slopes_and_skips_the_line_it_predicts(self):
        rng = np.random.default_rng(2)
        rows = [
            {"group": f"A{i}", "tram": i < 12, "runs": float(a), "catchment": float(b), "riders": 1.0}
            for i, (a, b) in enumerate(zip(rng.uniform(50, 500, 80), rng.uniform(1e3, 1e5, 80)))
        ]
        for r in rows:
            r["taps"] = np.exp(0.5 * r["tram"]) * r["runs"] ** 1.1 * r["catchment"] ** 0.4
        np.testing.assert_allclose(openings.fit(rows)["direct"], [0, 0.5, 1.1, 0.4], atol=1e-6)
        rows[0]["taps"] *= 50
        first = next(r for r in openings.crossed(rows) if r["group"] == "A0")
        self.assertAlmostEqual(first["pred"]["direct"] * 50 / rows[0]["taps"], 1, places=6)


class Response(unittest.TestCase):
    def agents(self, options):
        n = len(options)
        p = {
            "origin": np.zeros((n, 2)), "dest": np.full((n, 2), 3000.0), "time": np.full(n, 30000),
            "kind": np.zeros(n, int), "mode": np.arange(n) % 5, "region": np.arange(n) % 3,
        }
        x = np.array(options, "f4")
        drawn = [(np.arange(n), np.ones(n))]
        return response.Agents(p, drawn, [{"a": x}], (np.arange(n), x), [["a", "a"]])

    def test_longer_headway_and_repeated_departures(self):
        def option(line, headway, found=1):
            return [5, 0, 0, 20, 0, found, line, headway]

        w = (0.6, 0, 0.8, 17, 29)
        often = self.agents([[option(1, 5), option(0, 10)]] * 30)
        rarely = self.agents([[option(1, 30), option(0, 10)]] * 30)
        copies = self.agents([[option(1, 5), option(0, 10), option(1, 5), option(1, 5)]] * 30)
        self.assertGreater(often.riders(w)[0, 0], 1.3 * rarely.riders(w)[0, 0])
        self.assertAlmostEqual(often.riders(w)[0, 0], copies.riders(w)[0, 0], places=4)
        gone = self.agents([[option(1, 5, 0), option(0, 10)]] * 30)
        self.assertEqual(gone.riders(w)[0, 0], 0)

    def test_headway_counts_a_double_published_trip_once(self):
        graph = np.zeros((8, 8), "i4")
        graph[:, 0] = [30000, 30000, 30600, 31200, 31800, 30000, 40000, 50000]
        graph[5:, 5] = 1
        h = response.headways(graph)
        self.assertEqual(h[0], h[1])
        self.assertAlmostEqual(float(h[0]), 60 / 3, places=4)
        self.assertEqual(float(h[6]), 60)

    def test_lock_separates_fitting_from_checking(self):
        d = response.study()
        record = d["run"]
        self.assertEqual(response.code(), record["code"])
        train = {r["group"] for r in record["rows"] if r["train"]}
        self.assertFalse(train & {r["group"] for r in record["rows"] if not r["train"]})
        self.assertFalse({r["group"] for r in record["rows"]} & openings.LINES.keys())
        self.assertTrue(all("taps" not in r and "observed" not in r for r in record["lines"] + record["prospective"]))
        self.assertEqual(record["primary"], min(d["buses"], key=d["buses"].get))


class Evidence(unittest.TestCase):
    def test_held_groups_are_fixed_and_never_opened(self):
        split, _ = panel.reserve()
        held = {r["group"] for r in split["cases"] if r["sample"] == "holdout"}
        opened = registry.ledger()["target"]
        self.assertEqual(len(held), 80)
        self.assertTrue(all(registry.held(g) and g not in opened for g in held))
        permit = panel.permitted(split["cases"])
        for r in split["cases"]:
            if r["sample"] == "holdout":
                self.assertNotIn(r["group"], permit[r["end"]])

    def test_peers_recover_a_known_effect(self):
        rng = np.random.default_rng(4)
        names = [f"A{i}" for i in range(200)]
        before = {g: float(v) for g, v in zip(names, rng.uniform(100, 5000, 200))}
        local = {g: 0.2 if i < 40 else 0.05 for i, g in enumerate(names)}
        after = {g: v * np.exp(local[g] + rng.normal(0, 0.02)) for g, v in before.items()}
        after["A0"] *= np.exp(0.3)
        levels = {"202309": before, "202409": after}
        same = [(g, "202409", "one" if local[g] == 0.2 else "two") for g in names]
        peers = effects.Peers(levels, same, {"A0"})
        row = {"group": "A0", "pairs": [["202309", "202409"]]}
        row["peers"] = {"202409": float(peers.expected("A0", "202409", "one"))}
        self.assertAlmostEqual(effects.observe(row, levels)["effect"], 0.3, delta=0.06)
        self.assertLess(np.mean([abs(p["effect"]) for p in peers.placebo()]), 0.04)
        row["group"] = "missing"
        self.assertIsNone(effects.observe(row, levels))

    def test_steps_need_the_old_and_new_service_in_each_pair(self):
        months = ["202309", "202401", "202403", "202406", "202409", "202501", "202503"]
        level = np.array([30, 30, 30, 30, 60, 60, 60.0])
        self.assertEqual(
            registry.pairs(level, months, 3, 30, 60),
            [["202309", "202409"], ["202401", "202501"], ["202403", "202503"]],
        )
        level[0] = 60  # a doubled snapshot
        self.assertNotIn(["202309", "202409"], registry.pairs(level, months, 3, 30, 60))

    def test_no_service_change_means_no_effect(self):
        x = np.random.default_rng(1).normal(size=(300, 2))
        y = x @ [0.4, 0.2]
        y[:10] += 9
        b = study.robust(x, y, np.full(300, 0.1))
        np.testing.assert_allclose(b, [0.4, 0.2], atol=0.03)

    def test_lock_holds_no_outcome_and_scores_replay(self):
        record, sha = study.load(REFERENCE)
        first = {r["group"]: r["start"] for r in panel.reserve()[0]["cases"] if r["sample"] == "holdout"}
        for part in ("holdout", "prospective"):
            for r in record[part]:
                self.assertNotIn("observed", r)
        for r in record["holdout"]:
            self.assertTrue(all(e > first[r["group"]] for _, e in r["pairs"]))
        self.assertFalse({r["group"] for r in record["development"]} & set(first))
        saved = json.loads((REFERENCE / "results.json").read_bytes())
        now = study.study()
        self.assertEqual(now["sha"], sha)
        self.assertEqual(saved, json.loads(json.dumps(now["results"]["summary"])))

    def test_outcomes_of_another_forecast_are_refused(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / "x"
            study.seal(folder, {"split": "no"})
            with self.assertRaises(ValueError):
                panel.outcomes(folder)
            (folder / "outcomes.json").write_text('{"forecast": "other"}')
            with self.assertRaises(ValueError):
                study.study(folder)


if __name__ == "__main__":
    unittest.main()
