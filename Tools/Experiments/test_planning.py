"""Offline contract and regional result audits for the investment lab."""

import fcntl
import json
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace

import numpy as np

from citysim.planning import DATA, options
from citysim.planning.catalog import budget_of
from citysim.planning.metrics import summary, training, uncertainty
from citysim.planning.model import draws, itinerary, scenarios
from citysim.planning.preparation import skeleton
from citysim.planning.runner import select
from citysim.planning.search import propose
from citysim.planning.timetable import board, booking, compile_bank
from citysim.planning.value import economical
from citysim.planning.viewer import command, read_state, status


class Design(unittest.TestCase):
    def setUp(self):
        self.projects = [
            {
                "id": str(i),
                "route": str(i // 2),
                "cost": 50 + 5 * i,
                "kind": ["priority", "capacity", "frequency", "capacity"][i % 4],
                "refusals": 5 * i,
            }
            for i in range(24)
        ]
        self.lib = {x["id"]: x for x in self.projects}

    def test_feasibility_and_seed(self):
        for bad in [["1", "1"], ["0", "1"], ["90"], ["23", "20", "18", "16"]]:
            with self.assertRaises(ValueError):
                budget_of(bad, self.lib, 500)
        for invalid in [
            {"budget": 501},
            {"workers": 0},
            {"rounds": -1},
            {"seed": True},
            {"repeats": 1},
        ]:
            with self.assertRaises(ValueError):
                options(**invalid)
        batch = propose(self.projects, [], 1, 50, 500)
        self.assertEqual(batch, propose(self.projects, [], 1, 50, 500))
        self.assertEqual(len(batch), 4)
        for i, t in enumerate(batch):
            t["score"] = i * 100
            self.assertLessEqual(t["cost"], 500)
        learned = propose(self.projects, batch, 2, 50, 500)
        self.assertFalse(any(t["ids"] == x["ids"] for x in batch for t in learned))
        changed = propose(
            self.projects, [{**x, "score": -x["score"]} for x in batch], 2, 50, 500
        )
        self.assertNotEqual(learned, changed)

    def test_pairing_and_stress(self):
        tests = scenarios("2027-01-05", 23, 6)
        self.assertEqual(tests, scenarios("2027-01-05", 23, 6))
        self.assertEqual(len(tests), 10)
        self.assertEqual(tests[3]["date"], "2027-01-09")
        self.assertEqual(tests[2]["date"], "2027-01-08")
        homes = np.array([75001, 91234] * 500)
        pm = np.arange(2, 400, 2)
        amdraw, pmdraw = draws(tests[5], homes, pm)
        np.testing.assert_array_equal(
            np.bincount(amdraw, minlength=1000)[pm],
            np.bincount(pmdraw, minlength=len(pm)),
        )
        self.assertFalse(np.array_equal(amdraw, draws(tests[6], homes, pm)[0]))

    def test_paired_cost_and_recommendation(self):
        m = SimpleNamespace(
            weight=5,
            plans=[
                SimpleNamespace(requests=np.array([[75101, 91000], [93000, 75001]]))
            ],
        )
        a = np.zeros((2, 5), "i4")
        a[:, 0] = [-1, 1200]
        b = a.copy()
        b[:, 0] = [3600, 1800]
        result = summary(m, {}, [np.arange(2)], [a], [b])
        self.assertAlmostEqual(result["hours"], (10800 - 600) * 5 / 3600)
        self.assertEqual(result["penalties"][2] - result["penalties"][0], 10)
        tests = {k: result for k in ("base", "rain", "growth", "draw1", "draw2", "sat")}
        u = uncertainty(tests)
        self.assertFalse(u["passes"])  # Suburban riders lose time.
        self.assertEqual(
            select([{"id": 1, "uncertainty": u, "cost": 40, **training(tests)}]), 0
        )
        result["suburbs"] = 0
        self.assertTrue(uncertainty(tests)["passes"])
        self.assertEqual(select([]), 0)
        self.assertGreater(training(tests, "access")["score"], training(tests)["score"])
        self.assertEqual(options(goal="connections")["goal"], "connections")
        with self.assertRaises(ValueError):
            options(goal="execute")

    def test_lean_variant_uses_fresh_joint_replay(self):
        winner = {
            "id": 3,
            "ids": ["0", "2", "4"],
            "results": {"base": {"hours": 1000}},
            "marginals": {"0": 0.1, "2": 0.2, "4": 20},
        }
        state = {
            "trials": [winner],
            "chosen": 3,
            "cases": scenarios("2027-01-05", 31, 4),
            "completed": 0,
            "expected": 0,
            "options": {"budget": 500},
        }
        calls = []

        def evaluate(ids, case, sample):
            calls.append(list(ids))
            return [np.array([[3600 if not ids else 1800, 0, 0, 0, 0]])]

        model = SimpleNamespace(
            library=self.lib,
            prepare=lambda case: None,
            plans=[SimpleNamespace(requests=np.array([[75120, 93000]]))],
            weight=5,
            sample=lambda case: [np.array([0])],
            evaluate=evaluate,
        )
        result = economical(model, state, lambda message: None)
        self.assertEqual(result["ids"], ["4"])
        self.assertEqual(calls, [[], ["4"]] * len(state["cases"]))
        self.assertEqual(state["completed"], state["expected"])
        self.assertEqual(winner["ids"], ["0", "2", "4"])
        self.assertAlmostEqual(result["results"]["base"]["hours"], 2.5)


class Service(unittest.TestCase):
    def setUp(self):
        self.n = SimpleNamespace(
            routes=[{"mode": "bus"}],
            route_key={"b": 0},
            stops=range(3),
            _trips=np.zeros(2, dtype=[("direction", "i1")]),
        )
        self.t = 6 * 3600
        self.g = np.array(
            [
                [self.t + dep, self.t + dep + 100, stop, stop + 1, i, 0, 0, stop]
                for i in range(2)
                for stop, dep in enumerate([i * 600, i * 600 + 120])
            ],
            "i4",
        )
        self.plan = SimpleNamespace(graph=self.g)
        self.active = [
            {"kind": kind, "id": kind, "route": "b"}
            for kind in ["frequency", "priority"]
        ]
        self.bank = compile_bank(self.n, self.plan, self.active, [], 0)
        self.depart = np.full(2, self.t, "i4")
        self.template = itinerary(
            skeleton(
                self.n,
                self.g,
                np.array([0, 1, 2]),
                np.array([[0, 1, 0], [0, 1, 0]], "i4"),
                self.depart + 220,
            )
        )

    def assign(self, flags, base=None):
        return booking(
            self.bank,
            self.template,
            self.depart,
            np.array(flags, bool),
            10800,
            0,
            base,
            [0],
        )

    def arrive(self, assigned, seats=5):
        return (
            board(
                self.bank,
                assigned,
                np.array([seats], "i4"),
                5,
                7200,
                self.depart,
                np.arange(2),
            )[0]
            - self.t
        )

    def test_dated_priority_frequency_and_capacity(self):
        original = self.g.copy()
        base = self.assign([0, 0, 0])
        self.assertEqual(self.arrive(base).tolist(), [220, 820])
        self.assertEqual(self.arrive(base, 10).tolist(), [220, 220])
        self.assertEqual(self.arrive(self.assign([0, 1, 0], base)).tolist(), [220, 520])
        self.assertEqual(self.arrive(self.assign([0, 0, 1], base)).tolist(), [196, 796])
        self.assertEqual(self.arrive(base).tolist(), [220, 820])
        np.testing.assert_array_equal(original, self.g)
        self.assertEqual(self.bank.counts["frequency"], 1)

    def test_restricted_boarding(self):
        self.g[0, 6] = 1
        self.bank = compile_bank(self.n, self.plan, self.active, [], 0)
        assigned = self.assign([0, 0, 0])
        self.assertEqual(self.arrive(assigned, 10).tolist(), [820, 820])

    def test_stronger_rain_baseline(self):
        self.bank = compile_bank(self.n, self.plan, self.active, [], 0, 15)
        self.assertEqual(self.arrive(self.assign([0, 0, 0]), 10).tolist(), [250, 250])


class Live(unittest.TestCase):
    def test_controls_scope_and_lock(self):
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            name = "20270101-000000-abcdef"
            path = root / name
            path.mkdir()
            (root / "latest.json").write_text(json.dumps({"id": name}))
            (path / "state.json").write_text(
                json.dumps({"id": name, "status": "running", "revision": 4})
            )
            self.assertEqual(status(root, "", {})["run"]["status"], "interrupted")
            with self.assertRaises(ValueError):
                read_state(root, "../../other")
            with (root / "writer.lock").open("a") as f:
                fcntl.flock(f, fcntl.LOCK_EX)
                self.assertTrue(
                    status(root, "", {"since": f"{name}/4/running"})["unchanged"]
                )
                for a in ["pause", "resume", "stop"]:
                    command(root, {"action": a, "id": name})
                    self.assertEqual((path / "command").read_text(), a)
                for body in [
                    {"action": "start"},
                    {"action": "other"},
                    {"action": "stop", "id": "wrong"},
                ]:
                    with self.assertRaises(ValueError):
                        command(root, body)

    def test_regional_audit(self):
        runs = [json.loads(p.read_text()) for p in DATA.glob("*/state.json")]
        complete = [r for r in runs if r["status"] == "complete"]
        if not complete:
            self.skipTest("Run a local commute search for the regional audit")
        for run in complete:
            projects = {x["id"]: x for x in run["projects"]}
            self.assertEqual(run["expected"], run["completed"])
            finalists = [t for t in run["trials"] if t["id"] in run["shortlist"]]
            self.assertEqual(select(finalists), run["chosen"])
            if "alternative" in run:
                alt = run["alternative"]
                self.assertEqual(
                    alt["cost"],
                    budget_of(alt["ids"], projects, run["options"]["budget"]),
                )
                self.assertEqual(alt["uncertainty"], uncertainty(alt["results"]))
                self.assertEqual(set(alt["results"]), {x["id"] for x in run["cases"]})
            for p in run["trials"]:
                self.assertEqual(
                    p["cost"], budget_of(p["ids"], projects, run["options"]["budget"])
                )
                self.assertAlmostEqual(
                    p["score"],
                    training(p["results"], run["options"].get("goal", "commute"))[
                        "score"
                    ],
                )
                if "uncertainty" in p:
                    self.assertEqual(p["uncertainty"], uncertainty(p["results"]))
            folder = DATA / run["id"]
            if not run["chosen"]:
                continue
            p = next(t for t in finalists if t["id"] == run["chosen"])
            with (
                np.load(folder / "control.npz") as z,
                np.load(folder / f"delta-{p['id']}.npz") as changes,
            ):
                for i, key in enumerate(["am", "pm"]):
                    before = z[key][:, 0]
                    after = before + changes[key][:, 0]
                    outcomes = p["results"]["base"]["peaks"][i]
                    gains = np.where(before >= 0, before, 14400) - np.where(
                        after >= 0, after, 14400
                    )
                    unit = run["identity"]["weight"]
                    self.assertAlmostEqual(gains.sum() * unit / 3600, outcomes["hours"])
                    self.assertEqual(
                        np.count_nonzero(gains > 0) * unit, outcomes["faster"]
                    )
