"""Counterfactual rail, search and optional saved experiment audits."""

import json
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace

import numpy as np

from citysim.gtfs.assignment import scan
from citysim.gtfs.replay import index, replay
from citysim.rail import DATA
from citysim.rail.engine import access, elapsed, extend, insert
from citysim.rail.report import publish
from citysim.rail.search import feedback, learn, search, suggest, write
from citysim.rail.validate import portfolio, score, shortlist


def stub(track=1, x=2.34, line="A"):
    return {
        "track": track,
        "name": line,
        "at": 500,
        "lat": 48.8,
        "lon": x,
        "line": line,
        "service": [[4, 5], [6, 4]],
        "nearby": 100,
        "platforms": 3,
        "hubs": [],
    }


class Intervention(unittest.TestCase):
    def setUp(self):
        # One train continues through B, another service picks up at D.
        self.g = np.array(
            [
                [100, 200, 0, 1, 0, 0, 0, 10],
                [200, 250, 3, 2, 1, 1, 0, 15],
                [220, 320, 1, 2, 0, 0, 0, 11],
            ],
            dtype="i4",
        )

    def test_running_time_and_flags(self):
        g = self.g.copy()
        g[0, 6] = 3
        g[[0, 2], 4] = -5
        new, later = insert(g, [(0, 0.5)], 4, 60)
        self.assertEqual(later.tolist(), [False, False, True])
        self.assertEqual(new[:, 0].tolist(), [100, 195, 200, 280])
        self.assertEqual(new[:, 1].tolist(), [165, 260, 250, 380])
        self.assertEqual(new[:, 6].tolist(), [1, 2, 0, 0])
        self.assertEqual(new[:2, 2:4].tolist(), [[0, 4], [4, 1]])
        self.assertEqual(g[0, 3], 1)
        self.assertEqual(len(set(new[:, 7])), 4)
        for bad in [[], [(0, 0)], [(0, 0.1), (2, 0.2)]]:
            with self.assertRaises(ValueError):
                insert(g, bad, 4, 60)

    def test_graph_access_capacity_and_new_connection(self):
        base = (
            np.array([0, 1, 2, 2], "i4"),
            np.array([[0, 0], [2, 0]], "i4"),
            np.arange(5, dtype="i4"),
            np.array([[i, 120] for i in range(4)], "i4"),
        )
        walks = np.array([1000, 1000, 0])
        platform = np.array([700, 900, 1000, 10])
        extra = access(base, walks, platform, 4)
        g, _ = insert(self.g, [(0, 0.5)], 4, 60)
        q = np.array([[0, 0, 0, 1, 0], [0, 0, 2, 1, 0]], "i4")
        ptr, legs, arr = scan(g, q, extra, 180, 1)
        np.testing.assert_array_equal(arr, [380, 380])
        net = SimpleNamespace(
            stops=range(5), _trips=np.zeros(2, dtype=[("direction", "i1")])
        )
        result = replay(
            g,
            *index(net, g),
            np.array([5, 10]),
            5,
            7200,
            legs,
            ptr[:-1],
            ptr[1:],
            q[:, 4],
            arr,
        )
        self.assertEqual(result[0].tolist(), [380, -3])
        self.assertEqual(result[3].tolist(), [0, 1])
        self.assertLessEqual(result[6].max(), 5)
        # Shift the connecting service beyond the walk from the new stop.
        changed = self.g.copy()
        changed[1, :2] = [300, 354]
        g, _ = insert(changed, [(0, 0.5)], 4, 60)
        ptr, legs, arr = scan(g, q, extra, 180, 1)
        self.assertEqual(arr[0], 354)
        self.assertEqual(ptr[1], 2)
        self.assertEqual(legs[1, 2], 128)

    def test_walk_edges_and_unserved_penalty(self):
        ptr, t = extend(
            np.array([0, 1, 1]),
            np.array([[0, 33]], "i4"),
            np.array([2, 1, 2]),
            np.array([1, 2, 0]),
            [1, 2, 3],
            3,
        )
        self.assertEqual(ptr.tolist(), [0, 1, 2, 4])
        self.assertEqual(t.tolist(), [[0, 33], [2, 2], [1, 1], [0, 3]])
        self.assertEqual(
            elapsed(np.array([-1, -3, 440]), np.array([200] * 3)).tolist(),
            [14400, 14400, 240],
        )


class Agents(unittest.TestCase):
    def test_access_penalty_and_rider_split(self):
        # Five gained journeys and ten lost. A longer penalty must hurt the project.
        peaks = [
            {"hours": 15, "requests": 10, "gained_access": 5, "lost_access": 0},
            {"hours": -30, "requests": 10, "gained_access": 0, "lost_access": 10},
        ]
        home = np.array([75056, 92002])
        total = score(
            peaks,
            [
                {"home": home, "seconds": np.array([10800, 0])},
                {"home": home, "seconds": np.array([-10800, -10800])},
            ],
            5,
        )
        self.assertEqual(total["sensitivity"], [-10, -15, -20])
        self.assertEqual([x["hours"] for x in total["zones"]], [0, -15])
        proposal = {"id": 3}
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp)
            np.savez(
                path / "trial-3.npz",
                am_seconds=[10800, 0],
                am_users=[True, False],
                pm_seconds=[-10800, -10800],
                pm_users=[False, False],
            )
            record = {"history": [{}, {}, {}, proposal], "meta": {}}
            result = {"proposal": proposal, "total": total, "peaks": peaks, "meta": {}}
            report = publish(path, record, [result], {"label": "</script><b>End"})
            html = (path / "report.html").read_text()
            self.assertIn('id="snapshot"', html)
            self.assertNotIn("</script><b>End", html)
            self.assertNotIn("<script src=", html)
            self.assertNotIn('rel="stylesheet"', html)
            self.assertIsNone(report["selected"])
            self.assertEqual(
                report["results"][0]["breakdown"],
                {"users": 15, "other": -30, "benefit": 15, "cost": 30},
            )
            result["peaks"][0]["hours"] += 1
            with self.assertRaises(ValueError):
                publish(path, record, [result], {})

    def test_signal_changes_prediction(self):
        a, b = stub(), stub(2, 2.42, "B")
        obs = [{"site": a, "hours": 100, "se": 1}, {"site": b, "hours": -100, "se": 2}]
        pred, sigma = learn(obs, [a, b])
        self.assertGreater(pred[0], pred[1])
        self.assertTrue(np.all(sigma > 0))
        obs[0]["hours"] = -400
        self.assertLess(learn(obs, [a, b])[0][0], learn(obs, [a, b])[0][1])

    def test_parallel_order_resume_feedback_and_isolation(self):
        sites = [stub(i, 2.25 + 0.012 * i, str(i)) for i in range(9)]
        lab = SimpleNamespace(
            n=SimpleNamespace(meta={"sha256": "id"}),
            plans=[
                SimpleNamespace(
                    meta={"day": "test", "plan_hash": "p", "graph_hash": "g"}
                )
            ],
            seconds=60,
            atlas=SimpleNamespace(seeds=lambda: sites, propose=lambda *args: None),
            screen=lambda s, sample, seed: {"hours": s["track"] - 4, "se": 1},
        )
        with tempfile.TemporaryDirectory() as tmp:
            p = Path(tmp)
            initial = search(lab, p, rounds=1, batch=2, workers=2)
            both = search(lab, p, rounds=2, batch=2, workers=2)
            serial = search(lab, p / "control", rounds=2, batch=2, workers=1)
            self.assertEqual(initial["history"], both["history"][:2])
            self.assertEqual(both["history"], serial["history"])
            self.assertEqual(len({h["site"]["track"] for h in both["history"]}), 4)
            entry = {
                "meta": both["meta"],
                "proposal": both["history"][0],
                "total": {"hours": -40},
            }
            write(p / "trial-0.json", entry)
            observed = feedback(p, both)
            self.assertEqual(observed[0]["hours"], -40)
            self.assertNotEqual(both["history"][0]["hours"], -40)
            self.assertIsNone(publish(p, both, [entry], {})["selected"])
            with self.assertRaises(ValueError):
                search(lab, p, rounds=3, batch=2, seed=123)
            next_batch = suggest(lab.atlas, p, both)
            self.assertEqual(next_batch["validated"], [0])
            extended = search(lab, p, rounds=3, batch=2, workers=1)
            for proposal in next_batch["proposals"]:
                observation = extended["history"][proposal["id"]]
                self.assertEqual(proposal, {k: observation[k] for k in proposal})
            self.assertEqual(extended["rounds"][-1]["validated"], [0])
            cohort = portfolio(extended, 2)
            self.assertEqual(len(cohort), 3)
            self.assertEqual(cohort[0]["id"], 0)

    def test_shortlist_spreads_across_lines(self):
        proposals = [
            {"id": i, "site": stub(i, x, line), "hours": 100 - i, "se": 1}
            for i, (x, line) in enumerate(
                [(2.3, "A"), (2.32, "A"), (2.301, "B"), (2.35, "C")]
            )
        ]
        self.assertEqual([x["id"] for x in shortlist(proposals, 3)], [0, 3, 1])


class Regional(unittest.TestCase):
    def test_paired_results(self):
        file = DATA / "report.json"
        if not file.exists():
            self.skipTest("Complete a rail search for the regional audit")
        data = json.loads(file.read_text())
        self.assertTrue(data["results"])
        top = data["results"][0]
        self.assertEqual(
            data["selected"],
            top["proposal"]["id"] if top["total"]["hours"] > 0 else None,
        )
        for entry in data["results"]:
            trial = entry["proposal"]["id"]
            with np.load(DATA / f"trial-{trial}.npz") as z:
                for i, key in enumerate(("am", "pm")):
                    delta = z[key + "_seconds"]
                    details = entry["peaks"][i]
                    weight = details["requests"] / len(delta)
                    self.assertAlmostEqual(
                        delta.sum() * weight / 3600, details["hours"]
                    )
                    self.assertEqual(
                        details["faster"], np.count_nonzero(delta > 0) * weight
                    )
                    self.assertEqual(
                        details["slower"], np.count_nonzero(delta < 0) * weight
                    )
                total = entry["total"]
                split = entry["breakdown"]
                self.assertAlmostEqual(split["users"] + split["other"], total["hours"])
                self.assertAlmostEqual(split["benefit"] - split["cost"], total["hours"])
                self.assertAlmostEqual(
                    total["hours"], sum(x["hours"] for x in total["zones"])
                )
                self.assertAlmostEqual(total["hours"], total["sensitivity"][1])
