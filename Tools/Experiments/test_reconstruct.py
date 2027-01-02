"""Route generation, reconstruction and opt-in profile invariants."""

import json
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from types import SimpleNamespace
from unittest.mock import patch

import numpy as np
from scipy.sparse import csr_matrix

from citysim.gtfs.census import digest
from citysim.streets.calibration import reconstruct as rec
from citysim.streets.calibration.profile import reconstructed
from citysim.streets.routing import offsets


class Reconstruction(unittest.TestCase):
    def test_turns_in_both_directions(self):
        # A one-way chain with turns 0 -> 1 and 2 -> 3 forbidden.
        src = np.arange(4, dtype="i4")
        dst = src + 1
        marked = np.zeros(4, bool)
        forbid = offsets([0, 2], 4)
        for rev, e, expected in ((False, 1, [1, 2]), (True, 2, [2, 1])):
            u, v = (dst, src) if rev else (src, dst)
            links, parent, seconds = rec.tree(
                e, rev, u, v, offsets(u, 5), src, np.ones(4), forbid, np.array([1, 3]), marked, 10
            )
            np.testing.assert_array_equal(links, expected)
            np.testing.assert_array_equal(parent, [-1, 0])
            np.testing.assert_array_equal(seconds, [0, 1])
            self.assertFalse(marked.any())

    def test_departures_and_all_passages(self):
        r = SimpleNamespace(src=np.arange(4), cost=np.ones(4))
        t = SimpleNamespace(
            edges=np.array([0, 2]), area=np.zeros((2, 24)), depart=np.array([25000], dtype="i4")
        )
        extra = SimpleNamespace(
            source=np.array([0, -1]),
            path=np.array([0, 1, 2, 0, 1, 2, 3]),
            anchor=np.array([0, 2]),
            ptr=np.array([0, 3, 7]),
        )
        routes, starts, a = rec.proposals(r, t, extra, np.array([True, True]))
        self.assertEqual(starts[0], 25000)
        np.testing.assert_array_equal(routes, [0, 1, 1, 1, 1, 1])
        np.testing.assert_array_equal(a[:, 1:].toarray(), np.vstack([np.eye(5)] * 2))
        np.testing.assert_array_equal(a[:, 0].toarray().ravel(), [1, 0, 0, 0, 0] * 2)

    def test_shared_cap_not_multiplied_by_alternatives(self):
        a = csr_matrix([[1.0, 0.0, 1.0, 1.0, 1.0]])
        ix = rec.weights(a, np.array([10000.0]), 1, 5, np.array([0, 0, -1]))
        n = np.bincount(ix, minlength=5)
        self.assertEqual(n[0] + n[2] + n[3], 2)
        self.assertEqual(n[1], 1)
        self.assertEqual(n[-1], 8)

    def test_corridor_transfer_uses_training_only(self):
        # Two identical sets of 200 trips. Only one link has training counts.
        t = SimpleNamespace(
            edges=np.arange(2),
            ids=np.arange(200),
            visits=np.tile(np.arange(2), 200),
            ptr=np.arange(0, 401, 2),
        )
        old = SimpleNamespace(
            edges=np.repeat(t.edges, 5), hours=np.tile(np.arange(6, 11), 2), y=np.full(10, 100.0)
        )
        items = [
            {
                "edge": i,
                "department": "75",
                "split": split,
                "reserved": bool(i),
                "start": 6,
                "observed": value,
                "jam": 0,
            }
            for i, split, value in (
                (0, "train", 300),
                (0, "future", 500),
                (1, "unused", 900),
                (1, "test", 5000),
            )
        ]
        with patch("citysim.streets.calibration.network_fit.readings", return_value=[]):
            y = rec.transfer(t, np.ones(2, bool), old, items)
            self.assertAlmostEqual(y[5], 100 + 0.72 * (300 - 100))
            items[-1]["observed"] = 0
            np.testing.assert_array_equal(y, rec.transfer(t, np.ones(2, bool), old, items))
            np.testing.assert_array_equal(y[6:], 100.0)

    def test_assignment_rejects_probe_and_invalid_link(self):
        with TemporaryDirectory() as folder:
            path = Path(folder) / "routes-spatial.json"
            pool = path.parent / "routes/pool.npz"
            pool.parent.mkdir()
            file = pool.with_name("spatial.npz")

            def apply(edge, ids):
                # Row 1 is a passenger probe. Row 2 is the new route.
                d = SimpleNamespace(path=np.array([0, 1]), ptr=np.array([0, 1, 2]))
                np.savez(pool, path=[edge], ptr=[0, 1], source=[-1])
                np.savez(
                    file,
                    ix=[0, 1],
                    route=[0],
                    starts=[22500],
                    depart=[22000, 22500],
                    ids=ids,
                    pool=digest(pool),
                )
                cfg = {
                    "assignment": "spatial",
                    "pool_hash": digest(pool),
                    "assignment_hash": digest(file),
                }
                return reconstructed(path, cfg, d, np.array([0]), np.array([22000]), 3)

            np.testing.assert_array_equal(apply(2, [0, 2])[0], [0, 2])
            with self.assertRaises(ValueError):
                apply(2, [1, 2])
            with self.assertRaises(ValueError):
                apply(3, [0, 2])

    def test_saved_comparisons(self):
        path = rec.OUT / "report.json"
        if not path.exists():
            self.skipTest("Run reconstruct first")
        data = json.loads(path.read_text())
        for key, view in data["views"].items():
            old = data["fixed"][key]
            self.assertEqual(view["omitted"], 0)
            self.assertEqual(old["paris"]["local"], view["paris"]["baseline"])
            self.assertEqual(old["suburbs"]["local"], view["suburbs"]["baseline"])
            self.assertAlmostEqual(old["queue_brier"], view["baseline"]["brier"])
            self.assertEqual(view["tail"]["local"], rec.diagnostics(view["sites"], "local"))
            for now, previous in zip(view["sites"], old["sites"], strict=True):
                self.assertEqual(now["id"], previous["id"])
                for x, y in zip(now["rows"], previous["rows"], strict=True):
                    self.assertEqual(x["baseline"], y["local"])
                    self.assertEqual(x["local"] % 5, 0)
                    for k in ("day", "start", "end", "observed"):
                        self.assertEqual(x[k], y[k])

    def test_saved_route_legality(self):
        from citysim.streets import ROOT
        from citysim.streets.routing import turns

        if not (rec.OUT / "pool.npz").exists():
            self.skipTest("Run reconstruct first")
        extra = rec.read(rec.OUT / "pool.npz")
        with np.load(ROOT / "roads.npz") as data:
            r = SimpleNamespace(
                **{
                    k: data[k]
                    for k in ("src", "dst", "node", "way", "restrictions", "lanes", "bus")
                }
            )
        ptr, banned = turns(r)
        p = extra.path
        self.assertTrue((r.lanes[p] > r.bus[p]).all())
        self.assertEqual(extra.ptr[-1], len(p))
        self.assertTrue((np.diff(extra.ptr) > 0).all())
        transitions = np.ones(len(p) - 1, bool)
        transitions[extra.ptr[1:-1] - 1] = False
        np.testing.assert_array_equal(r.dst[p[:-1]][transitions], r.src[p[1:]][transitions])
        test = np.flatnonzero(transitions & (np.diff(ptr)[p[:-1]] > 0))
        for k in test:
            self.assertNotIn(p[k + 1], banned[ptr[p[k]] : ptr[p[k] + 1]])
        np.testing.assert_array_equal(
            np.add.reduceat(
                (p == np.repeat(extra.anchor, np.diff(extra.ptr))).astype(int), extra.ptr[:-1]
            ),
            1,
        )
