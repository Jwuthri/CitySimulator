"""Holdout integrity, economic assumptions and T3b travel mechanisms."""

import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import numpy as np

from citysim.line11.forecast import seal
from citysim.worklife import MODELS, REFERENCE
from citysim.worklife.forecast import code
from citysim.worklife.lab import adjust_shares, regular_mix
from citysim.worklife.metrics import metrics
from citysim.worklife.model import estimate, purchasing_power
from citysim.worklife.population import assign_jobs, attendance, employment
from citysim.worklife.report import page
from citysim.worklife.score import score, study
from citysim.worklife.sources import payroll
from citysim.worklife.tickets import average, days


class WorkLifeTests(unittest.TestCase):
    def test_reference(self):
        data = study(REFERENCE)
        f = data["run"]
        self.assertEqual(f["code"], code())
        self.assertEqual(set(f["models"]), set(MODELS))
        self.assertEqual(f["years"], [2025, 2024])
        self.assertEqual([len(r["stops"]) for r in f["service"]], [26, 33])
        self.assertEqual(f["controls"]["year"], 2023)
        self.assertEqual(f["controls"]["remoteYear"], 2022)
        self.assertNotIn("work", f["controls"]["sources"])
        self.assertEqual(f["controls"]["base"], 2021)
        self.assertEqual(f["controls"]["quarter"], "2023 Q4")
        for k, r in f["models"].items():
            if k == "flat":
                continue
            self.assertAlmostEqual(r["mean"], sum(r["origin"].values()))
            np.testing.assert_allclose(r["before"], f["train"]["mean"])
            self.assertAlmostEqual(r["mean"], np.mean(r["prediction"]))
        results = data["outcomes"]
        self.assertAlmostEqual(results["metrics"]["2025"]["gain"], 2.009252, places=5)
        self.assertEqual(results["metrics"]["2025"]["weekdayWins"], 5)
        self.assertAlmostEqual(results["metrics"]["2024"]["gain"], -0.481684, places=5)
        for y in (2024, 2025):
            obs = results["observed"][str(y)]
            self.assertEqual(set(obs["values"]), set(f["dates"][str(y)]))
            self.assertEqual(metrics(f, obs), results["metrics"][str(y)])

    def test_latest_is_separate(self):
        record = study(REFERENCE)["current"]
        c = record["controls"]
        self.assertEqual(c["year"], 2025)
        self.assertEqual(c["quarter"], "2026 Q3")
        self.assertEqual(len(c["payroll"]), 8)
        self.assertAlmostEqual(sum(c["shares"].values()), 1)
        self.assertGreater(c["flows"]["commuters"], 5e6)
        self.assertAlmostEqual(c["days"], 1.98)
        models = record["models"]
        self.assertGreater(models["office"]["mean"], models["latest"]["mean"])
        self.assertLess(models["three"]["mean"], models["latest"]["mean"])
        self.assertLess(models["squeeze"]["mean"], models["latest"]["mean"])
        for r in models.values():
            self.assertEqual(
                r["factors"], study(REFERENCE)["run"]["models"]["full"]["factors"]
            )

    def test_no_results_in_blind_report(self):
        d = study(REFERENCE, True)
        self.assertIsNone(d["current"])
        self.assertIsNone(d["outcomes"])
        report = page(REFERENCE, True)
        self.assertIn(d["sha"], report)
        self.assertNotIn("147427.833", report)
        self.assertNotIn("2026 Q3", report)

    def test_reject_changed_forecast_before_reading_outcomes(self):
        d = study(REFERENCE, True)["run"]
        with (
            tempfile.TemporaryDirectory() as tmp,
            patch("citysim.worklife.score.read") as raw,
        ):
            f = Path(tmp) / "new"
            d["code"]["worklife/model.py"] = "changed"
            seal(f, d)
            with self.assertRaises(ValueError):
                score(f)
            raw.assert_not_called()
            (f / "forecast.json").write_text("{}")
            with self.assertRaises(ValueError):
                score(f)
            raw.assert_not_called()

    def test_bad_outcome_summary(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / "result"
            d = study(REFERENCE)
            seal(folder, d["run"])
            d["outcomes"]["metrics"]["2025"]["gain"] = 0
            (folder / "outcomes.json").write_text(json.dumps(d["outcomes"]))
            with self.assertRaises(ValueError):
                study(folder)

    def test_equal_weekdays_and_missing_observations(self):
        counts = {d.isoformat(): 100 + d.weekday() for d in days(2025)}
        self.assertEqual(average(counts, 2025), [100, 101, 102, 103, 104])
        for d in days(2025):
            if d.weekday() == 4:
                del counts[d.isoformat()]
        with self.assertRaises(ValueError):
            average(counts, 2025)

    def test_work_tour_only(self):
        on_site = attendance(np.array([True, True, False]), np.full(3, 0.32), 1.98)
        np.testing.assert_allclose(on_site.mean(0), [1 - 0.32 * 1.98 / 5] * 2 + [1])
        self.assertLess(on_site[4, 0], on_site[1, 0])
        for count in [0, 2, 4.5, 5]:
            w = attendance(np.array([True]), np.ones(1), count)
            self.assertAlmostEqual(w.sum(), 5 - count)
            self.assertGreaterEqual(w.min(), 0)
        with self.assertRaises(ValueError):
            attendance(np.ones(1), np.ones(1), 6)

    def test_dept_pay_pooled_and_remote_share(self):
        p = {
            "job": np.array(["75117", "92012"]),
            "workers": np.arange(2),
            "mass": np.array([20, 10]),
            "household": np.zeros(2, int),
        }
        c = {
            "sector": {"75": 0.4, "92": 0.5},
            "remote": 0.32,
            "payroll": {"75": 1.10, "92": 1.04},
        }
        rate, wage = employment(p, c)
        self.assertAlmostEqual(np.average(rate, weights=p["mass"]), 0.32)
        self.assertGreater(rate[1], rate[0])
        np.testing.assert_allclose(wage[p["household"]], 1.07)
        for target in (0, 0.4, 0.999, 1):
            adjusted, _ = regular_mix(p, c, target)
            self.assertAlmostEqual(np.average(adjusted, weights=p["mass"]), target)
            self.assertTrue((adjusted <= 1).all())

    def test_budget_overrides_balance_and_keep_baseline(self):
        original = {"food": 0.2, "housing": 0.3, "other": 0.5}
        adjusted = adjust_shares(original, {"housing": 0.4})
        self.assertAlmostEqual(adjusted["other"], 0.4)
        self.assertAlmostEqual(original["other"], 0.5)
        for changes in ({"other": 0}, {"food": 0.9}, {"housing": -0.1}, {"typo": 0.05}):
            with self.assertRaises(ValueError):
                adjust_shares(original, changes)

    def test_workplace_update_keeps_return_home(self):
        p = {
            "zone": np.array(["75117"]),
            "home": np.array([[0.0, 0.0]]),
            "step": np.arange(2),
            "person": np.zeros(2, int),
            "purpose": np.array([1, 0]),
            "destination": np.array([[1.0, 1.0], [0.0, 0.0]]),
            "arrive": np.array([500, 1000]),
            "depart": np.array([490, 990]),
            "mode": np.array([2, 2]),
        }
        sites = (np.array([[4000.0, 0.0]]), None, np.array(["92012"]))
        out, stats = assign_jobs(p, {"75117": {"92012": 100}}, sites)
        self.assertEqual(stats["assigned"], 1)
        np.testing.assert_equal(out["destination"], [[4000, 0], [0, 0]])
        self.assertTrue((out["duration"] > 10).all())
        self.assertEqual(p["destination"][0, 0], 1)

    def test_real_income_only_discretionary(self):
        p = {
            "household": np.arange(2),
            "person": np.arange(2),
            "income": np.full(2, 2000),
            "poverty": np.full(2, 0.15),
            "purpose": np.array([1, 9]),
        }
        c = study(REFERENCE)["run"]["controls"]
        a, b = purchasing_power(p, np.arange(2), {}, c, np.ones(2))
        x, y = purchasing_power(p, np.arange(2), {}, c, np.full(2, 1.1))
        self.assertTrue((x > a).all())
        self.assertEqual(b[0], y[0])
        self.assertGreater(y[1], b[1])

    def test_calibration_is_fixed(self):
        args = (
            np.array([[0, 0], [1, 1]]),
            np.ones((5, 2)),
            np.array([True, False]),
            np.array([0, 1]),
        )
        ref = estimate(args, [100] * 5)
        smaller = estimate(
            (args[0], args[1] * 0.8, *args[2:]), [100] * 5, ref["factors"]
        )
        self.assertAlmostEqual(smaller["mean"], 0.8 * ref["mean"])

    def test_partial_payroll_raises(self):
        with (
            patch("citysim.worklife.sources.rows", return_value=[]),
            self.assertRaises(ValueError),
        ):
            payroll(2021, 2023 * 4 + 4)
