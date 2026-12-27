"""Small deterministic counterfactuals and optional full regional audit."""

import json
import unittest
from types import SimpleNamespace

import numpy as np
from citysim.day import DATA
from citysim.day.planner import GOALS, evaluate, proposals, rank
from citysim.day.population import PERSON, fill, ledger
from citysim.day.services import Shock, grid, response
from citysim.day.traffic import signal, simulate
from citysim.day.transit import adjust
from citysim.day.viewer import diary, query
from citysim.day.world import COST


def road(
    depart, storage=(8, 1), follow=None, stay=None, dark=False, close=-1, light=-1
):
    n = len(depart)
    arr = lambda a: np.array(a, dtype="i4")
    return simulate(
        arr([0, 1]),
        np.array([0, 2]),
        np.zeros(n, dtype="i4"),
        arr(depart),
        arr([-1] * n if follow is None else follow),
        arr([0] * n if stay is None else stay),
        arr([1, 15]),
        arr(storage),
        arr([2, 2]),
        arr([light, -1]),
        np.zeros(2, bool),
        arr([0, 0]),
        arr([0, 0]),
        np.full((1, 96), dark),
        arr([40]),
        close,
        0,
        80,
    )


class Streets(unittest.TestCase):
    def test_storage_and_spillback(self):
        tight = road([1, 2, 3])
        loose = road([1, 2, 3], (8, 8))
        self.assertGreater(tight[4][0, 0, 1], 0)
        self.assertEqual(loose[4][0, 0, 1], 0)
        self.assertGreater(tight[1][-1], loose[1][-1])
        np.testing.assert_array_equal(tight[3].sum(1), [3, 3])
        self.assertTrue(np.all(np.diff(tight[1]) > 0))

    def test_closure_and_return_chain(self):
        dep, arr, *_ = road([1, 5], follow=[1, -1], stay=[200, 0], close=0)
        self.assertGreaterEqual(arr[0], 95)
        self.assertEqual(dep[1], arr[0] + 200)

    def test_signal_phases_and_failure(self):
        self.assertEqual(signal(43, 0, False, 40), 37)
        self.assertEqual(signal(43, 0, True, 40), 0)
        self.assertEqual(signal(43, 0, True, 48), 5)
        live = road([1, 4], light=0)
        failed = road([1, 4], light=0, dark=True)
        self.assertGreater(failed[1][1], live[1][1])
        self.assertEqual(failed[4][0, 0, 6], 2)

    def test_bus_delays_and_reserved_lanes(self):
        g = np.array(
            [[100, 150, 0, 1, 1], [170, 220, 1, 2, 1], [230, 300, 2, 3, 2]], "i4"
        )
        values = np.zeros((1, 24))
        values[0, 0] = 90

        def run(reserved):
            return adjust(
                g,
                np.arange(3),
                np.zeros(3, "i4"),
                np.array([0, 1]),
                np.array([0]),
                np.array([reserved]),
                values,
            )

        out, count = run(False)
        self.assertEqual(out[1, 0], 260)
        self.assertEqual(out[2, 0], 230)
        self.assertEqual(count, 2)
        np.testing.assert_array_equal(run(True)[0], g)


class Population(unittest.TestCase):
    def test_no_population_rounding(self):
        z, w = fill(np.array([10, 6, 14]), np.array([10, 5, 0]), 5)
        np.testing.assert_array_equal(np.bincount(z, weights=w), [0, 1, 14])
        with self.assertRaises(ValueError):
            fill(np.array([1]), np.array([5]), 5)

    def test_overnight_shift_and_stranding(self):
        people = np.zeros(2, dtype=PERSON)
        people["role"] = [4, 0]
        people["weight"] = [5, 2]
        people["start"] = 6 * 3600
        people["back"] = 21 * 3600
        people["mode"] = [0, 2]
        people["local"] = 600
        people["dest"] = 1
        people["shop"] = 36000
        people["social"] = people["lunch"] = -1
        travel = np.full((2, 4, 2), -1, "i4")
        travel[1, 0, 0] = 30000
        actual = np.full((2, 8, 2), -1, "i4")
        occ, trips = ledger(
            people,
            np.array([[1, 0]] * 4),
            np.array([[0.0, 0.0], [1000.0, 0.0]]),
            np.arange(2),
            actual,
            travel,
        )
        self.assertTrue(np.all(occ.sum((0, 2)) == 7))
        self.assertEqual(occ[1, 0, 1], 5)
        self.assertEqual(occ[1, -1, 1], 5)
        self.assertEqual(occ[0, -1, 7], 2)
        self.assertEqual(trips[:, :, 3].sum(), 2)
        self.assertEqual(actual[1, 4, 0], -1)
        self.assertGreater(actual[0, 3, 0], actual[0, 5, 1])


class Cascade(unittest.TestCase):
    def test_power_and_pump_recovery(self):
        load = np.full((3, 96), 100.0)
        ties = np.array([[1, 2], [0, 2], [0, 1]])
        s = Shock(start=60, end=150)
        a = grid(load, ties, 0, s, ())
        self.assertFalse(a.off[:, :4].any())
        self.assertTrue(a.off[:, 4:10].all())
        self.assertFalse(a.water[:, 5].any())
        self.assertTrue(a.water[:, 6].all())
        self.assertFalse(a.off[:, 12:].any())
        b = grid(load, ties, 0, s, ("isolate", "signals", "water", "hospital"))
        self.assertTrue(b.off[0, 4])
        self.assertFalse(b.off[1:].any() or b.dark.any() or b.restricted.any())
        self.assertTrue(a.off[1, 5])
        with self.assertRaises(ValueError):
            Shock(start=59).validate(["75112"], 10)

    def test_care_capacity_and_response(self):
        calls = SimpleNamespace(
            hub=np.array([0]),
            service=np.array([0]),
            base=np.array([90]),
            zone=np.zeros(3, int),
            time=np.array([0, 1, 2]),
            crew=np.array([4]),
            beds=np.array([3]),
            severity=np.array([2, 1, 0]),
            duration=np.array([3600, 3600, 3600]),
        )
        off = np.ones((1, 96), bool)
        stats = np.zeros((1, 24, 7))
        a, w = response(calls, SimpleNamespace(off=off, restricted=off), stats, ())
        self.assertGreater(w[1], w[2])
        stats[0, 0, 0] = 3
        b, v = response(calls, SimpleNamespace(off=off, restricted=~off), stats, ())
        self.assertGreater(b[0], a[0])
        self.assertLess(v.sum(), w.sum())

    def test_search_constraints_and_control(self):
        s = SimpleNamespace(
            metrics={"areas": 1, "dark_crossings": 4, "water": 1, "spill_hours": 3},
            system=SimpleNamespace(restricted=np.array([True])),
        )
        combos = list(proposals(s, 7))
        self.assertIn(("signals", "water"), combos)
        self.assertTrue(all(sum(COST[k] for k in c) <= 7 for c in combos))
        base = dict.fromkeys(set().union(*GOALS.values()), 100.0)
        base["income_minutes"] = [10]
        score, eligible = evaluate(
            base, dict(base, travel=40, income_minutes=[11]), 0.25
        )
        self.assertFalse(eligible)
        self.assertEqual(score["Mobility"], 60)
        trials = [
            None,
            {"scores": {"Mobility": 0}, "eligible": True, "cost": 0},
            {"scores": score, "eligible": False, "cost": 2},
        ]
        self.assertEqual(rank(trials, "Mobility"), 1)


class Regional(unittest.TestCase):
    def test_saved_day(self):
        folder = DATA / "lab"
        if not (folder / "report.json").is_file():
            self.skipTest("Prepare a regional day to verify it")
        d = json.loads((folder / "report.json").read_text())
        self.assertEqual(d["population"], sum(d["totals"]))
        call = None
        for i in [0, 1, d["chosen"]]:
            trial = d["trials"][i]
            a = query(DATA.parent, d["meta"]["timetable"], "/day-area", {"trial": i})
            self.assertTrue(np.all(np.sum(a["occ"], axis=1) == d["population"]))
            self.assertEqual(trial["metrics"]["blackout"], sum(a["power"]) / 4)
            if a["call"]:
                if i == 0:
                    call = a["call"]["id"]
                    self.assertEqual(a["call"]["difference"], 0)
                self.assertEqual(a["call"]["id"], call)
            for who in d["examples"]:
                events = diary(folder, d, who, trial)["events"]
                self.assertEqual(events[0][0], 0)
                self.assertEqual(events[-1][1], 86400)
                self.assertEqual(
                    [r[0] for r in events[1:]], [r[1] for r in events[:-1]]
                )
        for goal in GOALS:
            self.assertEqual(d["winners"][goal], rank(d["trials"], goal))
