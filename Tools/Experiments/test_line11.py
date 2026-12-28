"""Historical forecast separation, service accounting and scoreboard invariants."""

import json
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace

import numpy as np

from citysim.line11 import BEFORE, DESIGN, NEW
from citysim.line11.agents import transition
from citysim.line11.forecast import load, seal
from citysim.line11.inputs import mean, sample_days
from citysim.line11.operations import fleet, queues, roads
from citysim.line11.report import REFERENCE, dashboard, page
from citysim.line11.score import collect, compare, control_panel, metrics, stamp
from citysim.line11.supply import shorten129


class Model(unittest.TestCase):
    def test_terminal_direction_and_turns(self):
        self.assertEqual(fleet([[0, 10], [16, 26]], []), 2)
        self.assertEqual(fleet([[0, 10]], [[14, 24]]), 1)
        self.assertEqual(fleet([[0, 10]], [[13, 23]]), 2)

    def test_boarding_carries_queue(self):
        arrivals = np.zeros((15, 2))
        arrivals[1] = [7, 2]
        before = arrivals.sum(0)
        board, wait, misses, peak, _, _ = queues(
            np.array([[2.0, 3.0], [6.0, 7.0]]), arrivals, 5.0
        )
        np.testing.assert_allclose(board + arrivals.sum(0), before)
        self.assertEqual(peak, 5)
        self.assertEqual(misses[0], 2)
        self.assertAlmostEqual(wait[0], 15.0)
        self.assertGreater(misses[1], 1)
        self.assertAlmostEqual(arrivals.sum(), 0)

    def test_displaced_demand(self):
        prior = np.array([[0.8, 0.2], [0.2, 0.8]])
        old = np.array([[20.0, 20.0], [8.0, 2.0]])
        np.testing.assert_allclose(transition(prior, prior, old, np.zeros(2)), old)
        after = np.array([[0.7, 0.1, 0.2], [0.1, 0.8, 0.1]])
        out = transition(prior, after, old, np.array([-4.0, 3.0]))
        np.testing.assert_allclose(out.sum(1), [36, 13])
        self.assertTrue((out > 0).all())
        shifts, total, _ = roads(
            SimpleNamespace(groups=np.array([0, 1])),
            np.array([14.0, 7.0]),
            np.array([10.0, 10.0]),
        )
        self.assertGreater(shifts[0], 0)
        self.assertLess(shifts[1], 0)
        self.assertEqual(total, 1)

    def test_bus_reconstruction(self):
        path = ["Mairie de Montreuil", "Hôpital", "Vassou - Lénine", "Porte des Lilas"]
        runs = [
            (path, np.arange(4), np.arange(4)),
            (path[::-1], np.arange(4), np.arange(4)),
        ]
        a, b = shorten129(runs)
        self.assertEqual(a[0], path[:3])
        self.assertEqual(b[0], a[0][::-1])
        self.assertEqual(b[2][0], 1)


class Backtest(unittest.TestCase):
    def test_seal_and_reject_changes(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "seal"
            h = seal(path, {"before": 2023})
            self.assertEqual(load(path), ({"before": 2023}, h))
            with self.assertRaises(FileExistsError):
                seal(path, {})
            (path / "outcomes.json").write_text('{"forecast":"changed"}')
            with self.assertRaises(ValueError):
                page(path)
            (path / "forecast.json").write_text("{}")
            with self.assertRaises(ValueError):
                load(path)

    def test_compare_only_complete_controls(self):
        days = sample_days(2025)
        s = {"controls": dict.fromkeys("abcd", 10), "dates": {"2025": days}}
        rows = {"control " + k: {"days": dict.fromkeys(days, 10)} for k in "abcd"}
        del rows["control d"]["days"][days[0]]
        self.assertEqual(control_panel(s, {2025: rows}), list("abc"))
        with self.assertRaises(ValueError):
            mean(dict(rows["control d"], labels=["d"]), 2025)
        del rows["control c"]
        with self.assertRaises(ValueError):
            control_panel(s, {2025: rows})

    def test_real_archive_formats_and_rosny(self):
        self.assertEqual(stamp("13/11/24"), "2024-11-13")
        s = {
            "targets": ["Bus 48", NEW[-1]],
            "legacy": [],
            "controls": {},
            "dates": {"2025": ["2025-11-13"]},
        }
        header = [
            "jour",
            "codestiftrns",
            "codestifres",
            "codestifarret",
            "libellearret",
            "idzdc",
            "nbvald",
        ]
        rows = [
            ["13/11/2025", op, net, code, "ROSNY", "426280.0", n]
            for op, net, code, n in [
                (800, 805, 747, 600),
                (100, 110, 490773, 30),
                (100, 110, 490773, 5),
            ]
        ]
        obs, _ = collect(iter([header, *rows]), s, 2025, False)
        self.assertEqual(obs[NEW[-1]]["days"]["2025-11-13"], 35)
        header[3:6] = ["codestifligne", "libelleligne", "idgroupoflines"]
        obs, _ = collect(
            iter([header, ["2025-11-13", "100", "100", "048", "48", "A00943", "12"]]),
            s,
            2025,
            True,
        )
        self.assertEqual(obs["Bus 48"]["days"]["2025-11-13"], 12)

    def test_offsetting_errors(self):
        result = metrics({"a": 10, "b": 20}, {"a": 15, "b": 15}, ["a", "b"])
        self.assertEqual(result["bias"], 0)
        self.assertAlmostEqual(result["wape"], 1 / 3)

    def test_dashboard_source(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / "study"
            self.assertEqual(dashboard(folder), page(REFERENCE))
            seal(folder, {"name": "unscored"})
            with self.assertRaises(FileNotFoundError):
                dashboard(folder)
            (folder / "outcomes.json").write_text('{"forecast":"other"}')
            with self.assertRaisesRegex(ValueError, "another forecast"):
                dashboard(folder)

    def test_saved_forecast(self):
        folder = REFERENCE
        run, sha = load(folder)
        results = json.loads((folder / "outcomes.json").read_text())
        self.assertEqual(results["forecast"], sha)
        self.assertEqual(run["before"], BEFORE)
        self.assertEqual(run["design"], DESIGN)
        self.assertEqual([r["stops"] for r in run["network"]], [13, 19, 19])
        self.assertAlmostEqual(sum(run["weights"]), 1)
        for y in ("2024", "2025"):
            self.assertNotIn(f"ferre-{y}.zip", run["files"])
            data = results["years"][y]
            self.assertEqual(
                compare(run, data["records"], int(y), data["panel"])["scores"],
                data["scores"],
            )
            for k in run["targets"]:
                self.assertEqual(set(data["records"][k]["days"]), set(run["dates"][y]))
            for t in run["agents"]:
                rail = t["outputs"][y]["package"]["rail"]
                self.assertAlmostEqual(
                    rail["boarded"] + rail["unserved"], rail["arrivals"]
                )
                self.assertLessEqual(rail["peak_load"], rail["capacity"] + 1.0e-6)
        self.assertIn(sha, page(folder))
