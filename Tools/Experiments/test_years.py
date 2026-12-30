"""Historical reconstruction and locked surface network tests."""

import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from citysim.line11.forecast import seal
from citysim.years import REFERENCE
from citysim.years.diagnostics import checks
from citysim.years.forecast import code
from citysim.years.metrics import assess, width
from citysim.years.network import change
from citysim.years.report import page
from citysim.years.score import score, study
from citysim.years.tickets import aggregate, dates
from citysim.years.training import train


class YearsTests(unittest.TestCase):
    def test_recompute(self):
        d = study(REFERENCE)
        self.assertEqual(d["run"]["code"], code())
        self.assertEqual(len(d["run"]["rows"]), 30)
        m = d["results"]["groups"]
        self.assertEqual(m["primary"]["n"], 22)
        self.assertEqual(m["station"]["n"], 13)
        self.assertEqual(m["primary"]["wins"], 12)
        self.assertAlmostEqual(m["primary"]["mae"], 0.3010998061)
        self.assertEqual(checks(d)["replay"]["later"], 9)
        self.assertEqual(checks(d)["stable"]["n"], 15)

    def test_counterfactual(self):
        row = {
            "base": 100,
            "group": "new",
            "controls": dict.fromkeys("abcde", 100),
            "prediction": 0.25,
            "point": 125,
            "width": 0.1,
        }
        actual = {**dict.fromkeys("abcd", 120), "e": 300, "new": 150}
        result = assess(row, actual)
        self.assertEqual(result["without"], 120)
        self.assertAlmostEqual(result["impact"], 0.25)
        self.assertEqual(result["error"], 0)
        self.assertTrue(result["hit"])
        del actual["a"], actual["b"]
        self.assertIn("reason", assess(row, actual))
        self.assertIn("reason", assess(row, {}))

    def test_dates(self):
        x = {d: 50 + i for d, i in dates(2024).items()}
        self.assertEqual(
            aggregate({"ok": x, "bad": dict(list(x.items())[:4])}, 2024), {"ok": 52}
        )

    def test_baseline_filters(self):
        cases = [
            (2023, 2024, "demo", {}, {}, [], "pattern"),
            (2024, 2025, "next", {}, {}, [], "pattern"),
        ]

        def reader(y, allowed, rail=False):
            if rail:
                self.assertEqual(allowed("station"), y <= 2023)
            else:
                self.assertEqual(allowed("demo"), y <= 2023)
                self.assertEqual(allowed("next"), y <= 2024)
            return {}, None

        with (
            patch("citysim.years.training.projects", return_value=(cases, {})),
            patch("citysim.years.training.gates"),
            patch(
                "citysim.years.training.nearby", return_value={"demo": ("station", 0)}
            ),
            patch("citysim.years.training.read", side_effect=reader),
        ):
            train({})

    def test_missing_calibration(self):
        self.assertIsNone(width(["a"], {}, {}))
        v = dict.fromkeys(range(30), 100)
        self.assertAlmostEqual(width(v, v, v), 0)

    def test_geometry(self):
        xy = [[i * 400, 0] for i in range(10)]
        self.assertIsNone(change({"xy": xy}, {"xy": xy[::-1]}))
        self.assertEqual(change({"xy": xy}, {"xy": xy + [[4200, 0]]}), [10])
        self.assertIsNone(change({"xy": xy}, {"xy": xy + [[9000, 0]]}))

    def test_snapshot_totals(self):
        data = json.loads((REFERENCE / "municipalities.json").read_bytes())
        sealed = study(REFERENCE, True)["run"]
        self.assertEqual(len(data["stocks"]), 11)
        for year, rows in data["stocks"].items():
            self.assertEqual(
                [sum(col) for col in zip(*rows.values())], sealed["years"][year][""]
            )
            self.assertGreater(len(rows), 1200)

    def test_blind_and_tamper(self):
        html = page(REFERENCE, True)
        self.assertNotIn("136558.367", html)
        self.assertNotIn("3174260", html)
        with (
            tempfile.TemporaryDirectory() as d,
            patch("citysim.years.tickets.read") as read,
        ):
            f = Path(d) / "case"
            run = study(REFERENCE, True)["run"]
            run["code"]["forecast.py"] = "different"
            seal(f, run)
            with self.assertRaises(ValueError):
                score(f)
            read.assert_not_called()
