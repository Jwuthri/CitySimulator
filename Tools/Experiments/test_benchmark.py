"""Validate calibration, paired locking, observation identity and interval scoring."""

import csv
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import numpy as np

from citysim.benchmark import CALIBRATION, MODEL, TESTS, targets
from citysim.benchmark.calibrate import calibrate, uncertainty
from citysim.benchmark.forecast import training
from citysim.benchmark.report import REFERENCE, dashboard, page, spreadsheet, study
from citysim.benchmark.score import collect, compare, interval_score, score, verify
from citysim.line11.forecast import seal


class Training(unittest.TestCase):
    def test_only_line_11_enters_calibration(self):
        labels, _, _ = training()
        tests = set().union(*TESTS.values())
        for y in (2024, 2025):
            self.assertEqual(set(labels[y]), set(CALIBRATION))
            self.assertTrue(set(labels[y]).isdisjoint(tests))
        self.assertNotIn("M478860", targets("Line 14", 2024))
        self.assertIn("M478860", targets("Line 14", 2025))

    def test_hold_out_both_years(self):
        keys = list(CALIBRATION) * 2
        x = np.array([[1, i < 6, i % 6 == 5] for i in range(12)], float)
        raw = np.arange(1, 37, dtype=float).reshape(12, 3)
        actual = raw.mean(axis=1) * 1.5
        original = calibrate(keys, x, raw, actual)
        actual[[0, 6]] *= 5
        changed = calibrate(keys, x, raw, actual)
        for i in (0, 6):
            self.assertEqual(original["held"][i], changed["held"][i])
        self.assertNotEqual(original["coefficients"], changed["coefficients"])
        self.assertAlmostEqual(sum(original["weights"]), 1)
        with self.assertRaises(ValueError):
            calibrate(keys[:-1], x[:-1], raw[:-1], actual[:-1])

    def test_seeded_prediction_ranges(self):
        rows = [
            {"predictions": {MODEL: p}, "sigma": {MODEL: 0.3}, "base": 0}
            for p in [10, 25]
        ]
        first = uncertainty(rows, 23)
        self.assertEqual(first, uncertainty(rows, 23))
        self.assertEqual(first["predictions"][MODEL], 35)
        for item in [*rows, first]:
            a, b = item["ranges"][MODEL]["95"]
            lo, hi = item["ranges"][MODEL]["80"]
            self.assertTrue(a < lo < item["predictions"][MODEL] < hi < b)


class BlindRun(unittest.TestCase):
    def test_spreadsheets(self):
        with tempfile.TemporaryDirectory() as tmp:
            for blind in (True, False):
                path = Path(tmp) / "forecast.csv"
                spreadsheet(study(REFERENCE, blind), path)
                with path.open(encoding="utf-8-sig", newline="") as src:
                    rows = list(csv.DictReader(src))
                self.assertEqual(len(rows), 126)
                self.assertEqual("observed" in rows[0], not blind)
                self.assertTrue(
                    all(float(r["low_95"]) < float(r["high_95"]) for r in rows)
                )
                if not blind:
                    self.assertEqual(
                        sum(
                            r["model"] == MODEL and r["inside_80"] == "True"
                            for r in rows
                        ),
                        15,
                    )

    def test_require_both_projects_before_reading(self):
        run, _ = verify(REFERENCE)
        with (
            tempfile.TemporaryDirectory() as parent,
            patch("citysim.benchmark.score.observe") as read,
        ):
            folder = Path(parent) / "locked"
            seal(folder, run)
            with (folder / "forecast.json").open("ab") as f:
                f.write(b" ")
            with self.assertRaisesRegex(ValueError, "changed"):
                score(folder)
            run["projects"].pop("RER E")
            folder = Path(parent) / "half"
            seal(folder, run)
            with self.assertRaisesRegex(ValueError, "Both projects"):
                score(folder)
            read.assert_not_called()

    def test_report_hides_observations_when_blind(self):
        run, sha = verify(REFERENCE)
        with tempfile.TemporaryDirectory() as parent:
            folder = Path(parent) / "locked"
            self.assertEqual(dashboard(folder), page(REFERENCE))
            self.assertEqual(seal(folder, run), sha)
            self.assertEqual(page(REFERENCE, blind=True), page(folder))
            self.assertNotIn("DEFENSE RER E", page(folder))
            (folder / "outcomes.json").write_text('{"forecast":"wrong"}')
            with self.assertRaises(ValueError):
                page(folder)
            self.assertIn(sha, page(folder, blind=True))

    def test_scores_recomputed_from_observations(self):
        run, sha = verify(REFERENCE)
        data = json.loads((REFERENCE / "outcomes.json").read_text())
        self.assertEqual(data["forecast"], sha)
        scores = compare(run, data["records"])
        for key, value in scores.items():
            self.assertEqual(value, data[key])
        self.assertEqual(scores["pooled"][MODEL]["n"], 21)
        self.assertEqual(scores["original"][MODEL]["n"], 16)
        self.assertEqual(scores["identified"][MODEL]["n"], 20)
        self.assertEqual(scores["pooled"][MODEL]["80"]["hits"], 15)
        self.assertEqual(scores["pooled"][MODEL]["95"]["hits"], 19)
        for y, entries in data["records"].items():
            for v in entries.values():
                self.assertEqual(set(v["days"]), set(run["days"][y]))
                for d, taps in v["days"].items():
                    self.assertEqual(
                        taps, sum(w.get(d, 0) for w in v["components"].values())
                    )

    def test_partial_case_omits_total(self):
        run, _ = verify(REFERENCE)
        records = json.loads((REFERENCE / "outcomes.json").read_text())["records"]
        records["2024"]["M63284"]["actual"] = None
        scores = compare(run, records)
        self.assertIsNone(scores["groups"]["Line 14"]["2024"]["total"])
        self.assertEqual(scores["totals"][MODEL]["n"], 3)
        self.assertEqual(scores["pooled"][MODEL]["n"], 20)


class Observations(unittest.TestCase):
    header = (
        "jour",
        "codestiftrns",
        "codestifres",
        "codestifarret",
        "libellearret",
        "idzdc",
        "nbvald",
    )

    def test_shared_station_excludes_rer_a_and_metro(self):
        d = "2024-11-13"
        rows = [
            [d, op, net, stop, "DEFENSE", 71517.0, count]
            for op, net, stop, count in [
                (100, 110, 414, 140),
                (810, 801, 393, 250),
                (800, 805, 1230, 40),
                (800, 854, 394, 7),
            ]
        ]
        data, _ = collect(iter([self.header, *rows]), [d], ["S71517"])
        self.assertEqual(data["S71517"]["actual"], 47)
        self.assertEqual(len(data["S71517"]["components"]), 2)

    def test_distinct_operator_and_missing_days(self):
        d = "2024-11-13"
        airport = [d, 760, 760, "00490909", "Aéroport d'Orly", "-1", "<5"]
        data, small = collect(
            iter([self.header, airport]), [d, "2024-11-14"], ["M63284"]
        )
        self.assertEqual(small, 1)
        self.assertTrue(data["M63284"]["additional"])
        self.assertEqual(data["M63284"]["days"][d], 2.5)
        self.assertIsNone(data["M63284"]["actual"])
        airport[4] = "Orly Ville"
        with self.assertRaises(ValueError):
            collect(iter([self.header, airport]), [d], ["M63284"])

    def test_interval_score_penalizes_width_and_misses(self):
        self.assertEqual(interval_score([8, 12], 10, 80), 4)
        self.assertEqual(interval_score([7, 15], 10, 80), 8)
        self.assertAlmostEqual(interval_score([8, 12], 13, 80), 14)
        self.assertAlmostEqual(interval_score([8, 12], 6, 95), 84)
