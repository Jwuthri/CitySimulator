"""Checks for independent travel inputs, turn costs and the reserved street replay."""

import json
import unittest
from types import SimpleNamespace

import numpy as np

from citysim.streets.calibration import movements as mv
from citysim.streets.calibration import od
from citysim.streets.calibration.network_fit import read
from citysim.streets.routing import _search, offsets, roads, turn_delay, turns


class MovementTests(unittest.TestCase):
    def test_direction_and_explicit_protection(self):
        tags = {"busway:right": "lane", "highway": "secondary", "lanes": "1", "oneway": "yes"}
        self.assertTrue(od.ambiguous(tags, False))
        self.assertFalse(od.ambiguous(tags, True))
        for k, v in (
            ("highway", "busway"),
            ("access", "no"),
            ("psv:lanes", "designated"),
            ("motor_vehicle:forward", "no"),
            ("bus:lanes", "designated"),
            ("lanes:bus", "1"),
        ):
            self.assertFalse(od.ambiguous({**tags, k: v}, False))
        r = SimpleNamespace(
            lanes=np.array([1, 2]),
            bus=np.array([1, 1]),
            kind=np.array([2, 3]),
            src=np.arange(2),
            rate=np.array([0, 1]),
        )
        od.apply_links(r, np.array([0]))
        self.assertEqual(r.lanes.tolist(), [2, 2])
        self.assertEqual(r.bus.tolist(), [1, 1])
        with self.assertRaises(ValueError):
            od.apply_links(r, np.array([0]))

    def test_morning_rpc(self):
        def row(key, day="2026-09-08", time="06:30:00", dest="75"):
            values = [""] * 19
            values[1], values[3], values[4], values[8], values[18] = key, day, time, "92", dest
            values[5:7] = ["2.3", "48.87"]
            values[15:17] = ["2.4", "48.88"]
            return values

        data = [
            row("one"),
            row("one"),
            row("two", "2026-09-05"),
            row("three", time="11:00:00"),
            row("four", dest="13"),
            row("five", "2026-12-01"),
        ]
        self.assertEqual(list(od.rides(data)), [(48.87, 2.3, 48.88, 2.4, 23400)])

    def test_turn_cost_changes_path_but_not_restrictions(self):
        src = np.array([0, 1, 1, 2], dtype="i4")
        dst = np.array([1, 3, 2, 3], dtype="i4")
        heading = np.array([[0.0, 0.0], [-np.pi / 2, 0.0], [0.0, 0.0], [np.pi / 2, 0.0]])
        self.assertEqual(turn_delay(heading, 0, 1), 13)
        self.assertEqual(turn_delay(heading, 0, 3), 5)
        self.assertEqual(turn_delay(heading, 0, 2), 0)

        def search(bearings, banned=False):
            args = (offsets([0] if banned else [], 4), np.array([2], dtype="i4"))
            path, _, ok = _search(
                src,
                dst,
                offsets(src, 4),
                np.arange(4, dtype="i4"),
                np.array([1.0, 2.0, 2.0, 2.0]),
                *args,
                np.zeros((4, 1)),
                np.array([[0, 3]]),
                60.0,
                bearings,
            )
            self.assertTrue(ok[0])
            return list(path)

        self.assertEqual(search(None), [0, 1])
        self.assertEqual(search(heading), [0, 2, 3])
        self.assertEqual(search(heading, True), [0, 1])

    def test_no_cross_trip_turns(self):
        pool = SimpleNamespace(
            ptr=np.array([0, 1, 3]), path=np.array([0, 1, 2]), kind=np.array([2, 2])
        )
        feat = mv.route_features(
            SimpleNamespace(src=np.arange(3)), pool, np.arange(3), np.zeros((3, 2))
        )
        np.testing.assert_array_equal(feat[:, 12], [0, 0, 1])
        np.testing.assert_array_equal(feat[:, 17], [0, 1, 0])

    def test_correction_ignores_held_out_counts(self):
        x = np.zeros((3, 5))
        predict = SimpleNamespace(predict=lambda x: np.ones_like(x))

        def estimate(value):
            y = np.full_like(x, 9.0)
            y[-1] = value
            return mv.smooth(predict, x, y, np.array([0, 1]), np.array([2]), np.ones((3, 3)))

        np.testing.assert_array_equal(estimate(1), estimate(1e6))
        self.assertGreater(estimate(np.nan)[1, 0, 0], 1)

    def test_saved_route_legality(self):
        if not (od.FOLDER / "pool.npz").exists():
            self.skipTest("Run movements first")
        pool = read(od.FOLDER / "pool.npz")
        r = roads()
        od.apply_links(r, pool.changes)
        ptr, invalid = turns(r)
        edges = pool.path
        self.assertEqual(len(edges), pool.ptr[-1])
        self.assertTrue((r.lanes[edges] > r.bus[edges]).all())
        transition = np.ones(len(edges) - 1, dtype=bool)
        transition[pool.ptr[1:-1] - 1] = False
        self.assertFalse(np.any((r.dst[edges[:-1]] != r.src[edges[1:]]) & transition))
        for i in np.flatnonzero(transition & (np.diff(ptr)[edges[:-1]] > 0)):
            e = edges[i]
            self.assertNotIn(edges[i + 1], invalid[ptr[e] : ptr[e + 1]])

    def test_paired_report(self):
        path = od.FOLDER / "report.json"
        if not path.exists():
            self.skipTest("Run movements first")
        report = json.loads(path.read_text())
        self.assertEqual(set(report["movements"]), {"spatial-original", "spatial-later"})
        for key, new in report["movements"].items():
            old = report["views"][key]
            self.assertEqual(new["paris"]["baseline"], old["paris"]["local"])
            self.assertEqual(new["omitted"], 0)
            self.assertNotIn("mean", new)
            for a, b in zip(new["sites"], old["sites"], strict=True):
                self.assertEqual((a["id"], a["edge"]), (b["id"], b["edge"]))
                for x, y in zip(a["rows"], b["rows"], strict=True):
                    self.assertEqual(x["baseline"], y["local"])
                    self.assertEqual(x["local"] % 5, 0)
                    for k in ("day", "start", "end", "observed"):
                        self.assertEqual(x[k], y[k])
            urban = [
                x
                for s in new["sites"]
                if s["department"] == "75" and not s["label"].startswith(("PI ", "PE "))
                for x in s["rows"]
            ]
            self.assertAlmostEqual(
                new["urban"]["local"]["wape"],
                sum(abs(x["observed"] - x["local"]) for x in urban)
                / sum(x["observed"] for x in urban),
            )
