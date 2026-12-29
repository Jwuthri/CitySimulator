"""Household coordination, trip timing and locked Line 14 north comparison."""

import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

import numpy as np

from citysim.line11.forecast import seal
from citysim.tours import REFERENCE, TRAIN
from citysim.tours.destinations import place
from citysim.tours.forecast import estimate
from citysim.tours.households import conflicts, reserve
from citysim.tours.report import page, payload
from citysim.tours.score import compare, gate, score
from citysim.tours.simulate import audit, schedule
from citysim.tours.travel import Travel


def pair():
    return {
        k: np.array(v)
        for k, v in {
            "age": [2, 2],
            "household": [0, 0],
            "joint": [-1, -1],
            "mode": [2, 2, 2, 2],
            "depart": [480, 900, 500, 950],
            "arrive": [520, 940, 540, 990],
            "person": [0, 0, 1, 1],
            "purpose": [1, 0, 1, 0],
            "step": [0, 1, 0, 1],
            "mass": [4.0, 4.0],
            "offsets": [0, 2, 4],
            "cars": [1, 1],
            "home": [[0.0, 0.0], [0.0, 0.0]],
            "destination": [[2000.0, 0], [0.0, 0.0], [2000.0, 0.0], [0.0, 0.0]],
            "slot": [-1, -1, -1, -1],
            "fixed": [True, False, True, False],
            "metres": [2000.0] * 4,
        }.items()
    }


class Costs:
    def costs(self, a, b, t):
        walk = np.linalg.norm(a - b, axis=1) / 60
        return np.column_stack([walk, *[np.full(len(a), 80.0) for _ in range(4)]])


class Tours(unittest.TestCase):
    def test_reservation_covers_whole_tour(self):
        p = pair()
        p["slot"], blocked = reserve(p)
        self.assertEqual(blocked, 1)
        np.testing.assert_equal(p["slot"], [0, 0, -1, -1])
        p["cars"][:] = 2
        p["slot"], blocked = reserve(p)
        self.assertEqual(blocked, 0)
        np.testing.assert_equal(p["slot"], [0, 0, 1, 1])
        self.assertFalse(conflicts(p).any())
        p["slot"][:] = 0
        np.testing.assert_equal(conflicts(p), [False, False, True, True])
        p["depart"][2:] += 500
        p["arrive"][2:] += 500
        self.assertFalse(conflicts(p).any())

    def test_cost_changes_destination_and_respects_fixed_work(self):
        p = pair()
        p["mode"][:] = 0
        p["purpose"][0] = 3
        p["fixed"][0] = False
        p["arrive"][0] = 490
        p["metres"][0] = 300
        options = np.repeat(p["destination"][:, None], 4, axis=1)
        options[:, 1, :] = [300.0, 0]
        result = place(p, options, Costs(), flexible=True)
        np.testing.assert_equal(result[0], [300, 0])
        np.testing.assert_equal(result[2], p["destination"][2])
        np.testing.assert_equal(result[3], p["home"][1])

    def test_joint_trip_and_propagated_delay(self):
        p = pair()
        p["age"][1] = 0
        p["joint"][:] = [1, 0]
        p["purpose"][:] = [7, 0, 2, 0]
        p["mode"][:] = 0
        p["arrive"][0] = 482
        p["depart"][1] = 486
        day = schedule(p, Costs())
        self.assertEqual(audit(day)["joint"], 1)
        self.assertEqual(day["depart"][0], day["depart"][2])
        self.assertEqual(day["arrive"][0], day["arrive"][2])
        self.assertGreaterEqual(day["depart"][1], day["arrive"][0])
        day["arrive"][0] += 1
        with self.assertRaises(ValueError):
            audit(day)

    def test_rail_delays_and_closed_gates(self):
        t = Travel.__new__(Travel)
        t.s = SimpleNamespace(
            hourly=np.ones((2, 24)) * 12, minutes=np.array([[0.0, 4.0], [4.0, 0.0]])
        )
        t.delay = np.zeros((2, 24))
        t.gates = lambda x: (x[:, :1].astype(int), x[:, 1:])
        args = (np.array([[0.0, 2.0]]), np.array([[1.0, 2.0]]), np.array([480]))
        base = t.rail(*args)[0]
        t.delay[0, 8] = 20
        np.testing.assert_allclose(t.rail(*args)[0], base + 20)
        t.s.hourly[0, 8] = 0
        self.assertTrue(np.isinf(t.rail(*args)[0]).all())


class Forecasts(unittest.TestCase):
    def test_shared_gates_preserve_preexisting_demand(self):
        values = {
            2023: {"M71545": [100.0, 100.0, 100.0]},
            "spring": {"M71545": [200.0, 200.0, 200.0]},
        }
        self.assertAlmostEqual(
            estimate(values, "M71545", "spring", {"M71545": 600}), 680.0
        )

    def test_fare_station_crosswalk(self):
        self.assertEqual(gate("1229", "CLICHY ST-OUEN ", "71545"), "M72126")
        self.assertEqual(gate("689", "PORTE DE CLICHY", "71545"), "M71545")
        with self.assertRaises(ValueError):
            gate("1229", "UNKNOWN", "71545")

    def test_blind_gate(self):
        self.assertEqual(
            [k for k in TRAIN if k.startswith("ferre")], ["ferre-2019.zip"]
        )
        data = payload(REFERENCE, True)
        self.assertIsNone(data["scores"])
        self.assertNotIn("ferre-2020.zip", page(REFERENCE, True))
        with (
            tempfile.TemporaryDirectory() as tmp,
            patch("citysim.tours.score.fetch") as reader,
        ):
            folder = Path(tmp) / "test"
            del data["run"]["stations"]["opening"]["M72126"]
            seal(folder, data["run"])
            with self.assertRaises(ValueError):
                score(folder)
            reader.assert_not_called()

    def test_saved_study(self):
        data = payload(REFERENCE)
        summary = data["scores"]["scores"]
        self.assertEqual(summary["opening"]["new"]["observed"], 12315)
        self.assertAlmostEqual(
            summary["opening"]["new"]["activity"]["wape"], 0.56514826
        )
        self.assertAlmostEqual(
            summary["opening"]["new"]["household"]["wape"], 0.68145530
        )
        self.assertAlmostEqual(
            summary["spring"]["new"]["household"]["wape"], 0.37374351
        )
        self.assertNotIn("M71545", summary["opening"]["means"])
        self.assertEqual(len(summary["spring"]["means"]), 4)
        self.assertEqual(data["run"]["behavior"]["spring"]["walk"], 0.0)
        self.assertGreater(data["run"]["behavior"]["spring"]["effect"]["mode"], 0)
        observed = data["scores"]["observations"]
        observed["opening"]["M71475"]["daily"].pop()
        with self.assertRaises(ValueError):
            compare(data["run"], observed)

    def test_household_examples(self):
        examples = payload(REFERENCE)["examples"]
        share = examples["One car, two drivers"]
        self.assertEqual(share["vehicles"], 1)
        self.assertEqual(len(share["members"]), 2)
        for m in share["members"]:
            self.assertTrue(any(t["spring"]["vehicle"] == 1 for t in m["trips"]))
        for window in ["train", "opening", "spring"]:
            first = [
                m["trips"][0][window] for m in examples["School drop-off"]["members"]
            ]
            self.assertEqual(first[0]["depart"], first[1]["depart"])
            self.assertEqual(first[0]["arrive"], first[1]["arrive"])
