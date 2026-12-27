"""Offline tests for queue equivalence, decisions, persisted memory and branching."""

import json
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile

import numpy as np
from citysim.gtfs import HOME, TransitNetwork, compile_feed
from citysim.gtfs.adapt import run
from citysim.gtfs.assignment import route
from citysim.gtfs.capacity import Boarding
from citysim.gtfs.choices import CAR, DETOUR, EARLY, LATE
from citysim.gtfs.learning import Workdays
from citysim.gtfs.learning_view import Diary, overview
from citysim.gtfs.replay import index, replay
from test_passengers import fixture


class Routines(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(temp.cleanup)
        d = Path(temp.name)
        fixture(d / "template.zip")
        with ZipFile(d / "template.zip") as src, ZipFile(d / "test.zip", "w") as dst:
            for k in src.namelist():
                data = src.read(k)
                if k == "trips.txt":
                    data += b"B,detour,weekday,0\nR,early_train,weekday,0\nR,late_train,weekday,0\n"
                if k == "stop_times.txt":
                    data += b"detour,A,1,08:01,08:01,0,0\ndetour,X,2,08:12,08:12,0,0\nearly_train,A,1,07:45,07:45,0,0\nearly_train,X,2,07:55,07:55,0,0\nlate_train,A,1,08:15,08:15,0,0\nlate_train,X,2,08:25,08:25,0,0\n"
                dst.writestr(k, data)
        compile_feed(d / "test.zip", d / "net")
        cls.n = TransitNetwork(d / "net")
        cls.addClassCleanup(cls.n.close)
        cls.p = route(
            cls.n,
            "2027-01-05",
            cls.n._positions,
            [[1, 2, 0, 2, 7 * 3600 + 58 * 60]] * 8 + [[1, 2, 0, 2, 7 * 3600 + 30 * 60]],
            weight=5,
            radius=10,
        )
        cls.kwargs = {
            "seed": 9,
            "alpha": 1.0,
            "review": 1.0,
            "car_share": 0.0,
            "bike_share": 0.0,
            "overrides": {"R": 5},
            "workers": 1,
        }

    def test_replay_matches_boarding(self):
        for p in (
            self.p,
            route(
                self.n,
                "2027-01-05",
                self.n._positions,
                [[1, 2, 0, 2, 23 * 3600 + 55 * 60]] * 3,
                weight=5,
                radius=10,
            ),
        ):
            b = Boarding(self.n, p, {"R": 5})
            out = replay(
                p.graph,
                *index(self.n, p.graph),
                b.capacity,
                5,
                7200,
                p.legs,
                p.offsets[:-1],
                p.offsets[1:],
                p.requests[:, 4].copy(),
                p.arrivals,
            )
            for j, v in [
                (0, b.arrival),
                (1, b.wait),
                (2, b.missed),
                (3, b.refused),
                (6, b.load),
                (7, b.denials),
            ]:
                np.testing.assert_array_equal(v, out[j])

    def test_learning_is_causal(self):
        w = Workdays(self.n, self.p, {}, **self.kwargs)
        day = w.step()
        self.assertEqual(day["changed"], 0)
        self.assertEqual(day["affected"], 35)
        self.assertTrue(np.any(w.chosen == DETOUR))
        self.assertTrue(np.any(w.menu.arrival[:, EARLY] > 0))
        self.assertTrue(np.any(w.menu.arrival[:, LATE] > 0))
        self.assertTrue(np.all(w.chosen < CAR))
        changed = w.step()
        self.assertGreater(changed["mode_changed"], 0)
        self.assertGreater(changed["route_changed"], 0)
        self.assertLess(changed["stranded"], day["stranded"])
        self.assertEqual(changed["requests"], 45)
        fixed = Workdays(self.n, self.p, {}, **dict(self.kwargs, review=0.0))
        for _ in range(4):
            row = fixed.step()
            self.assertEqual(row["affected"], day["affected"])
            self.assertEqual(row["changed"], 0)

    def test_branch_reproducible(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "demand").mkdir()
            (root / "demand/zones.json").write_text("{}")
            partial = root / "partial"
            kw = dict(self.kwargs, review=0.31)
            a = Workdays(self.n, self.p, {}, **kw)
            for _ in range(3):
                a.step(partial)
            a.save(partial)
            result = run(self.n, self.p, {}, root / "branch", days=4, source=partial, workers=1)
            for _ in range(4):
                expected = a.step()
            self.assertEqual(result, expected)
            b = Workdays.restore(self.n, self.p, {}, root / "branch")
            np.testing.assert_array_equal(a.estimate, b.estimate)
            np.testing.assert_array_equal(a.chosen, b.chosen)
            self.assertEqual(len(b.steps), 7)
            run(
                self.n,
                self.p,
                {},
                root / "more",
                days=1,
                source=partial,
                workers=1,
                options={"overrides": {"R": 100}},
            )
            change = Workdays.restore(self.n, self.p, {}, root / "more")
            self.assertEqual(change.interventions, [{"day": 4, "overrides": {"R": 100}}])
            self.assertEqual(change.steps[:3], a.steps[:3])
            self.assertEqual(change.steps[3]["summary"]["denied"], 0)
            diary = Diary(self.n, self.p, root / "branch")
            self.assertEqual(len(json.loads(json.dumps(diary.person(2)))["days"]), 7)
            with self.assertRaises(ValueError):
                diary.person(-1)
            with self.assertRaises(ValueError):
                Workdays.restore(self.n, self.p, {"2": 100}, partial)
            with self.assertRaises(FileExistsError):
                run(self.n, self.p, {}, partial, days=1)

    def test_driving_feedback(self):
        a = Workdays(self.n, self.p, {"2": 500}, **dict(self.kwargs, car_share=1.0))
        a.chosen[:] = CAR
        d = a.step()
        self.assertEqual(d["added_car_trips"], 45)
        self.assertGreater(d["road_pressure_pct"], 0)
        self.assertGreater(d["extra_car_km"], 0)
        self.assertEqual(d["denied"], 0)
        self.assertIsNone(d["mean_wait"])


@unittest.skipUnless(
    (HOME / "learning-fixed/report.json").exists() and (HOME / "learning/report.json").exists(),
    "prepare workday runs first",
)
class Region(unittest.TestCase):
    def test_real_region(self):
        with TransitNetwork() as n:
            a = overview(n, HOME / "learning")
            self.assertTrue(a["verified_control"])
            for day in a["days"]:
                self.assertEqual(day["arrived"] + day["stranded"] + day["no_route"], day["requests"])
                self.assertGreaterEqual(day["misses"], day["missed"])
                self.assertEqual(day["denied"], sum(l["denied"][day["day"] - 1] for l in a["lines"]))
            self.assertGreater(a["days"][-1]["changed"], 0)


if __name__ == "__main__":
    unittest.main()
