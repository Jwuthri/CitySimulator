"""Small deterministic calibration checks, plus the saved regional run when present."""

import gzip
import json
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from types import SimpleNamespace

import numpy as np
from citysim.gtfs.census import project
from citysim.streets.calibration import DATA
from citysim.streets.calibration.bus import actual, tune
from citysim.streets.calibration.fit import BASE, background, probabilities
from citysim.streets.calibration.observations import DAYS, Matcher, hour, split
from citysim.streets.calibration.profile import retime
from citysim.streets.calibration.report import dashboard, errors
from citysim.streets.queues import BIN, START, load


class Calibration(unittest.TestCase):
    def test_reject_stale_dashboard(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            (root / "calibration").mkdir()
            (root / "streets").mkdir()
            paths = {"road": "r", "graph": "g", "plan": "p"}
            (root / "calibration/report.json").write_text(json.dumps({"profile": {"paths": paths}}))
            (root / "streets/paths.json").write_text(json.dumps(paths))
            (root / "streets/roads.json").write_text(json.dumps({"sha256": "r"}))
            np.savez(root / "morning.npz", meta=json.dumps({"timetable": "t", "graph_hash": "g"}))
            self.assertEqual(dashboard(root, "t")["profile"]["paths"], paths)
            with self.assertRaises(ValueError):
                dashboard(root, "old")
            (root / "streets/roads.json").write_text(json.dumps({"sha256": "changed"}))
            with self.assertRaises(ValueError):
                dashboard(root, "t")

    def test_clock_and_holdout(self):
        self.assertEqual(hour("2026-09-15T05:00:00+00:00"), ("2026-09-15", 6))
        self.assertEqual(hour("2026-11-24T06:00:00+00:00"), ("2026-11-24", 6))
        with self.assertRaises(ValueError):
            hour("2026-09-15T07:00:00")
        for reserved, prior, future in ((True, "unused", "test"), (False, "train", "future")):
            x = {"department": "75", "reserved": reserved}
            self.assertEqual(split(dict(x, day=DAYS[0])), prior)
            self.assertEqual(split(dict(x, day=DAYS[-1])), future)

    def test_matching_uses_direction_not_just_proximity(self):
        r = SimpleNamespace(
            src=np.array([0, 1]),
            begin=np.array([0, 1]),
            end=np.array([1, 0]),
            kind=np.array([3, 3]),
            lanes=np.ones(2),
            bus=np.zeros(2),
            xy=np.array([[48.8, 2.1], [48.8, 2.11]]),
        )
        m = Matcher(r)
        point = project([48.8, 2.105])
        self.assertEqual(m.match(point, np.array([0, 1]), False)[0], 0)
        self.assertEqual(m.match(point, np.array([0, -1]), False)[0], 1)
        self.assertIsNone(m.match(point, np.array([1, 0]), False))
        self.assertIsNone(m.match(point + np.array([100, 0]), np.array([0, 1]), True))

    def test_real_passage_hour_and_carry(self):
        out = np.zeros((1, 24), np.int32)
        wait = np.zeros(1)
        # 06:59:58 ready, next representative exits ten seconds later.
        start = START + BIN * 6 - 3
        _, arrivals, _ = load(
            np.array([0], dtype="i4"),
            np.array([0, 1]),
            np.zeros(2, dtype="i4"),
            np.array([start, start], dtype="i4"),
            np.array([1], dtype="i4"),
            np.array([10.0]),
            np.array([-1.0]),
            5,
            80.0,
            2,
            out,
            wait,
        )
        self.assertEqual(arrivals[0, 5], 10)
        np.testing.assert_array_equal(out[0, 5:7], [5, 5])
        self.assertEqual(wait[0], 50)

    def test_unseen_labels_do_not_change_probabilities(self):
        x = np.column_stack([np.ones(8), np.arange(8)])
        mask = np.arange(8) < 6
        y = np.array([0, 1, 0, 1, 0, 1, 0, 0])
        a, _ = probabilities(x, y, mask)
        y[~mask] = 1
        b, _ = probabilities(x, y, mask)
        np.testing.assert_array_equal(a, b)
        self.assertTrue(np.all((a >= 0) & (a <= 1)))

    def test_deterministic_extra_demand(self):
        d = SimpleNamespace(row=np.arange(42), depart=np.arange(40) + 23000)
        old = background(d, BASE)
        params = {"extra": 0.6, "spread": 0.55}
        first = background(d, params)
        self.assertEqual(len(first[0]), 64)
        for orig, rep, copy in zip(old, first, background(d, params)):
            np.testing.assert_array_equal(rep[:40], orig)
            np.testing.assert_array_equal(rep, copy)
        self.assertLess(first[0].max(), 40)

    def test_bus_line_leakage_and_elapsed_time(self):
        entries = [
            {"line": "A", "observed": 150, "before": 100, "ring": 0, "split": "train"},
            {"line": "B", "observed": 20, "before": 100, "ring": 0, "split": "test"},
        ]
        self.assertEqual(tune(entries), [1.2, 1.0, 1.0])
        entries[1]["line"] = "A"
        with self.assertRaises(ValueError):
            tune(entries)
        g = np.zeros((4, 8), dtype="i4")
        g[:, 0] = [0, 120, 230, 400]
        g[:, 1] = g[:, 0] + 100
        g[:, 4] = [0, 0, 1, 2]
        shifted = retime(g, np.arange(4), np.array([1.1, 1.0, 1.0]), np.array([0, 0, 0, -1], dtype="i1"))
        np.testing.assert_array_equal(shifted[:, 0], [0, 130, 230, 400])
        np.testing.assert_array_equal(shifted[:, 1], [110, 242, 340, 500])

    def test_weighted_error_handles_zero(self):
        self.assertEqual(errors([0, 100], [5, 90])["wape"], 0.15)
        self.assertIsNone(errors([0], [1])["wape"])
        with self.assertRaises(ValueError):
            errors([1], [float("nan")])

    def test_observed_trip_csv_and_stop_matching(self):
        n = SimpleNamespace(
            db=SimpleNamespace(execute=lambda sql: [(8, "measured")]),
            stops=[{"id": "A"}, {"id": "Z"}],
            routes=[{"id": "L"}],
        )
        p = SimpleNamespace(graph=np.array([[0, 60, 0, 1, 8, 0]]))
        with TemporaryDirectory() as folder:
            file = Path(folder) / "actual.csv"
            header = "trip_id,origin,destination,date,elapsed_seconds,split\n"

            def read(line):
                file.write_text(header + line)
                return actual(
                    file,
                    n,
                    p,
                    np.array([0]),
                    np.array([0]),
                    np.array([0]),
                    np.array([8]),
                    np.array([1.0]),
                )

            row = "measured,A,Z,2026-11-24,90,test\n"
            self.assertEqual(read(row)[0]["observed"], 1.5)
            for invalid in (
                row + row,
                row.replace("A,Z", "Z,A"),
                row.replace("90", "nan"),
                row.replace("measured", "unknown"),
            ):
                with self.assertRaises(ValueError):
                    read(invalid)

    def test_saved_scores(self):
        if not (DATA / "report.json").exists():
            self.skipTest("Run the street calibration first")
        d = json.loads((DATA / "report.json").read_text())
        self.assertEqual(d["best"], int(np.argmin([t["score"] for t in d["trials"]])))
        with gzip.open(DATA / "predictions.json.gz") as src:
            rows = json.load(src)
        train = {o["edge"] for o in rows if o["split"] == "train"}
        test = [o for o in rows if o["split"] == "test"]
        self.assertFalse(train.intersection(o["edge"] for o in test))
        for paris, key in ((True, "paris"), (False, "suburbs")):
            z = [o for o in test if (o["department"] == "75") == paris]
            for side in ("before", "after"):
                x = errors([o["observed"] for o in z], [o[side] for o in z])
                self.assertAlmostEqual(x["mae"], d["scores"]["test"][key][side]["mae"])
