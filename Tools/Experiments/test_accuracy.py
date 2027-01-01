"""Regression tests for the opt-in regional accuracy experiment."""

import gzip
import json
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from types import SimpleNamespace

import numpy as np

from citysim.gtfs.census import digest
from citysim.streets.calibration import DATA
from citysim.streets.calibration.accuracy import connected, interval, summarize
from citysim.streets.calibration.fit import background
from citysim.streets.calibration.local import OUTPUT, extend, journeys
from citysim.streets.calibration.profile import apply


class Accuracy(unittest.TestCase):
    def test_motor_nonwork_window(self):
        p = {
            "mode": np.array([2, 2, 2, 3, 2]),
            "kind": np.array([0, 1, 2, 2, 3]),
            "time": np.array([5, 6, 10, 10, 11]) * 3600,
            "origin": np.arange(10).reshape(-1, 2),
            "dest": np.arange(10, 20).reshape(-1, 2),
        }
        places = np.array([[10, 5], [40, 55]])
        a, b, time = journeys(p, places, np.random.default_rng(741))
        self.assertEqual(set(a[:2, 0]), {0, 4})
        np.testing.assert_array_equal(b[:2], a[:2] + 10)
        self.assertEqual(len(time), 4)
        self.assertTrue(np.all(time[2:] >= 5 * 3600))
        self.assertTrue(np.all(time[2:] < 11 * 3600))

    def test_offsets_and_repeatable_sampling(self):
        with TemporaryDirectory() as tmp:
            path = Path(tmp) / "journeys.npz"
            np.savez(
                path,
                path=np.array([6, 7, 8]),
                ptr=np.array([0, 2, 3]),
                row=np.array([1, 0]),
                ok=np.ones(2, bool),
                split=1,
                depart=np.array([20000, 30000]),
                paths=json.dumps({"version": 2}),
            )
            # Last row is a passenger probe and must never be used as background.
            d = SimpleNamespace(
                row=np.array([0, 0, 0, 0, 1]),
                path=np.array([1, 2, 3]),
                ptr=np.array([0, 1, 3]),
                depart=np.arange(4) + 25000,
            )
            with self.assertRaises(ValueError):
                extend(d, path, {"version": 1}, 9)
            with self.assertRaises(ValueError):
                extend(d, path, {"version": 2}, 8)
            extend(d, path, {"version": 2}, 9)
            params = {"extra": 0.25, "capacity": 1.2, "spread": 1.0, "diary": 0.5, "service": 0.25}
            ids, time = background(d, params)
            np.testing.assert_array_equal(ids, [0, 0, 0, 0, 0, 3, 3, 2])
            np.testing.assert_array_equal(d.ptr, [0, 1, 3, 5, 6])
            np.testing.assert_array_equal(background(d, params)[1], time)
            self.assertTrue(np.all(abs(time[5:] - [20000, 20000, 30000]) <= 300))
            self.assertEqual(d.row[-1], 1)
            with self.assertRaises(ValueError):
                background(d, dict(params, diary=2))

    def test_broken_profile_rejected_before_modifying_paths(self):
        with TemporaryDirectory() as tmp:
            p = Path(tmp)
            np.save(p / "areas.npy", np.zeros(1, dtype="i1"))
            (p / "balanced.npz").write_bytes(b"changed")
            cfg = {
                "version": 2,
                "seed": 741,
                "areas_hash": digest(p / "areas.npy"),
                "paths": {},
                "params": {
                    "diary": 0.15,
                    "service": 0.3,
                    "capacity": 1.2,
                    "spread": 1,
                    "extra": 0.45,
                },
                "factors": [1, 1, 1],
                "balanced": True,
                "journeys_hash": "missing",
            }
            (p / "profile.json").write_text(json.dumps(cfg))
            with self.assertRaisesRegex(ValueError, "Invalid local journey profile"):
                apply(
                    p / "profile.json", SimpleNamespace(meta={}, d=None), SimpleNamespace(lines=[1])
                )

    def test_profile_keeps_passenger_probes_at_end(self):
        with TemporaryDirectory() as tmp:
            p = Path(tmp)
            np.save(p / "areas.npy", np.zeros(1, dtype="i1"))
            np.savez(
                p / "balanced.npz",
                paths="{}",
                row=np.array([0, 1]),
                ok=np.ones(2, bool),
                ptr=np.array([0, 1, 2]),
                path=np.array([2, 3]),
                split=1,
                depart=np.array([22000, 23000]),
            )
            cfg = {
                "version": 2,
                "seed": 741,
                "areas_hash": digest(p / "areas.npy"),
                "paths": {},
                "params": {"diary": 0.5, "service": 0.5, "capacity": 1.2, "spread": 1, "extra": 0},
                "balanced": True,
                "journeys_hash": digest(p / "balanced.npz"),
                "factors": [1, 1, 1],
            }
            (p / "profile.json").write_text(json.dumps(cfg))
            d = SimpleNamespace(
                row=np.array([0, 0, 1]),
                ptr=np.array([0, 1, 2]),
                path=np.array([0, 1]),
                depart=np.array([22111, 23333]),
            )
            model = SimpleNamespace(
                meta={},
                d=d,
                roads=SimpleNamespace(src=np.arange(4), metres=np.array([10, 20, 30, 40])),
            )
            w = SimpleNamespace(
                lines=[1], p=SimpleNamespace(graph=np.array([[1, 2, 3, 4, 5]])), ix=[np.array([0])]
            )
            apply(p / "profile.json", model, w)
            np.testing.assert_array_equal(d.row, [0, 0, 2, 3, 1])
            np.testing.assert_allclose(d.km, [0.01, 0.01, 0.03, 0.04, 0.02])
            self.assertEqual(len(d.depart), 4)
            self.assertEqual(model.capacity, 1.2)

    def test_bus_only_return_does_not_connect_cars(self):
        r = SimpleNamespace(
            node=np.arange(3),
            src=np.array([0, 1, 1, 2]),
            dst=np.array([1, 0, 2, 1]),
            lanes=np.ones(4),
            bus=np.array([0, 0, 0, 1]),
        )
        np.testing.assert_array_equal(connected(r), [True, True, False, False])

    def test_repeated_readings_stay_in_same_block(self):
        r = SimpleNamespace(dst=[0, 1], pos=np.array([[48.85, 2.34], [48.85, 2.34]]))
        sites = [
            {"edge": i, "rows": [{"observed": 100, "baseline": 80, "local": new}]}
            for i, new in enumerate((100, 90))
        ]
        result = interval(sites, r)
        self.assertEqual(result, {"blocks": 1, "points": [15.0, 15.0]})

    def test_saved_comparison(self):
        if not (OUTPUT / "report.json").exists():
            self.skipTest("Run the accuracy command for the full comparison")
        data = json.loads((OUTPUT / "report.json").read_text())
        self.assertEqual(data["best"], np.argmin([x["score"] for x in data["trials"]]))
        self.assertEqual(data["baseline_hash"], digest(DATA / "predictions.json.gz"))
        with gzip.open(DATA / "predictions.json.gz") as f:
            source = json.load(f)
        for paris, key in [(True, "paris"), (False, "suburbs")]:
            rows = [
                r for s in data["sites"] if (s["department"] == "75") == paris for r in s["rows"]
            ]
            self.assertEqual(summarize(rows), data[key])
            expected = sorted(
                (r["observed"], r["after"])
                for r in source
                if r["split"] == "test" and (r["department"] == "75") == paris
            )
            self.assertEqual(sorted((r["observed"], r["baseline"]) for r in rows), expected)
