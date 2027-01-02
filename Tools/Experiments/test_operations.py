"""Access, evaluation and replay checks for the withheld Paris morning."""

import json
import unittest
from types import SimpleNamespace
from unittest.mock import patch

import numpy as np

from citysim.streets.calibration import operations as op
from citysim.streets.calibration import street_data as sd
from citysim.streets.calibration.network_fit import samples
from citysim.streets.routing import roads, turns


class OperationsTests(unittest.TestCase):
    def test_spans_all_mornings(self):
        row = {"date_debut": min(sd.DATES), "date_fin": max(sd.DATES)}
        self.assertTrue(sd.active(row))
        self.assertFalse(sd.active(dict(row, date_debut=sd.DATES[1])))
        self.assertFalse(sd.active(dict(row, date_fin=sd.DATES[-2])))
        self.assertFalse(sd.active(dict(row, date_fin=None)))

    def test_destination_access_and_barricades(self):
        # 0->1->2->3 crosses the zone. 1 and 2 are inside.
        path = np.array([0, 1, 2, 0, 1, 1, 2])
        ptr = np.array([0, 3, 5, 7])
        zone = np.array([False, True, False])
        inside = np.array([False, True, True, False])
        args = path, ptr, np.arange(3), np.arange(3), np.arange(1, 4)
        flags = op.affected(*args, np.zeros(3, bool), zone, inside)
        np.testing.assert_array_equal(flags, [2, 0, 0])
        flags = op.affected(*args, zone, zone, inside)
        np.testing.assert_array_equal(flags, [3, 1, 1])

    def test_earlier_reserved_readings_never_become_targets(self):
        rows = [
            {
                "edge": i,
                "department": "75",
                "reserved": i == 1,
                "start": 6,
                "split": split,
                "observed": q,
                "jam": 0,
            }
            for i, split, q in [
                (1, "unused", 3456),
                (1, "test", 6543),
                (2, "train", 10),
                (2, "future", 990),
            ]
        ]
        with patch("citysim.streets.calibration.network_fit.readings", return_value=[rows[0]]):
            _, _, _, y, risk = samples(rows, np.array([1, 2]), False)
        self.assertTrue(np.isnan(y[:5]).all() and np.isnan(risk[:5]).all())
        self.assertEqual(y[5], 10)

    def test_overlap_audit_preserves_readings(self):
        def site(key, delta=0):
            return {
                "id": key,
                "label": "Test",
                "department": "75",
                "rows": [
                    {"day": "a", "start": i, "observed": i + delta, "baseline": 5, "local": 10}
                    for i in range(6, 11)
                ],
            }

        data = {"sites": [site("one"), site("two"), site("three", 1)]}
        before = [s["rows"].copy() for s in data["sites"]]
        audit = op.overlap(
            data, [dict(x, site="outside", reserved=False) for x in reversed(before[0])]
        )
        self.assertEqual(audit["urban"], 2)
        self.assertEqual(audit["separate"]["local"]["n"], 5)
        self.assertEqual(data["sites"][0]["parallel"], ["two"])
        self.assertEqual([s["rows"] for s in data["sites"]], before)

    def test_detour_integrity(self):
        r = SimpleNamespace(src=np.array([0, 0, 2]), dst=np.array([1, 2, 1]))
        c = SimpleNamespace(inside=np.zeros(3, bool), blocked=np.array([0]), zone=np.array([], int))
        z = SimpleNamespace(
            flags=np.array([1]),
            ix=np.array([0]),
            row=np.array([0, 1]),
            depart=np.array([21600]),
            ok=np.array([True, True]),
            ptr=np.array([0, 2, 3]),
            path=np.array([1, 2, 2]),
        )

        def run():
            d = SimpleNamespace(ptr=np.array([0, 1]), path=np.array([0]))
            return op.extend(r, d, np.array([0]), np.array([20000]), c, z)

        ids, start, _ = run()
        np.testing.assert_array_equal(ids, [1, 2])
        np.testing.assert_array_equal(start, [20000, 21600])
        z.path[-1] = 0
        with self.assertRaises(ValueError):
            run()
        z.row[0] = -1
        with self.assertRaises(ValueError):
            run()

    def test_saved_paths(self):
        if not (sd.FOLDER / "routes.npz").exists():
            self.skipTest("Run operations first")
        r = roads()
        op.od.apply_links(r, op.read(op.od.FOLDER / "pool.npz").changes)
        z = op.read(sd.FOLDER / "routes.npz")
        c = op.read(sd.FOLDER / "context.npz")
        self.assertTrue(z.ok.all())
        self.assertLessEqual(z.gaps.max(), 250)
        self.assertTrue(np.all((c.factors > 0) & (c.factors <= 2)))
        ptr, invalid = turns(r)
        edges = z.path
        self.assertTrue((r.lanes[edges] > r.bus[edges]).all())
        valid = np.ones(len(edges) - 1, bool)
        valid[z.ptr[1:-1][(z.ptr[1:-1] > 0) & (z.ptr[1:-1] < len(edges))] - 1] = False
        self.assertFalse(np.any((r.dst[edges[:-1]] != r.src[edges[1:]]) & valid))
        for i in np.flatnonzero(valid & (np.diff(ptr)[edges[:-1]] > 0)):
            e = edges[i]
            self.assertNotIn(edges[i + 1], invalid[ptr[e] : ptr[e + 1]])
        flags = op.affected(
            edges,
            z.ptr,
            z.row,
            r.src,
            r.dst,
            np.isin(np.arange(len(r.src)), c.blocked),
            np.isin(np.arange(len(r.src)), c.zone),
            c.inside,
        )
        self.assertFalse(flags.any())

    def test_saved_comparison(self):
        path = sd.FOLDER / "report.json"
        if not path.exists():
            self.skipTest("Run operations first")
        report = json.loads(path.read_text())
        self.assertEqual(set(report["operations"]), {"spatial-original", "spatial-later"})
        for key, new in report["operations"].items():
            old = report["movements"][key]
            self.assertEqual(new["urban"]["baseline"], old["urban"]["local"])
            self.assertNotIn("mean", new)
            urban = []
            for a, b in zip(new["sites"], old["sites"], strict=True):
                self.assertEqual((a["id"], a["edge"]), (b["id"], b["edge"]))
                for x, y in zip(a["rows"], b["rows"], strict=True):
                    self.assertEqual(x["baseline"], y["local"])
                    self.assertEqual(x["local"] % 5, 0)
                    for k in ("day", "start", "end", "observed"):
                        self.assertEqual(x[k], y[k])
                if a["department"] == "75" and not a["label"].startswith(("PI ", "PE ")):
                    urban.extend(a["rows"])
            self.assertEqual(new["urban"]["local"]["n"], len(urban))
            self.assertAlmostEqual(
                new["urban"]["local"]["wape"],
                sum(abs(x["observed"] - x["local"]) for x in urban)
                / sum(x["observed"] for x in urban),
            )
