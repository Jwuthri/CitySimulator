"""Small synthetic networks, independent of the local Paris downloads."""

import tempfile
import unittest
from pathlib import Path

import numpy as np
from citysim.gtfs import TransitNetwork, compile_feed
from citysim.gtfs.assignment import route
from citysim.gtfs.learning import Workdays
from citysim.streets.importer import compile_roads, directions
from citysim.streets.queues import BIN, START, load
from citysim.streets.routing import Router, roads
from citysim.streets.traffic import board, shift
from test_passengers import fixture


class Import(unittest.TestCase):
    def test_access_and_lanes(self):
        def parse(**tags):
            return list(directions({"highway": "primary", **tags}))

        self.assertFalse(parse(access="private"))
        self.assertEqual(
            parse(oneway="-1", lanes="2", maxspeed="50")[0], (True, 2, 0, True, 50, True, True)
        )
        self.assertEqual(parse(junction="roundabout")[0][0], False)
        self.assertEqual(len(parse(junction="roundabout")), 1)
        self.assertEqual(
            parse(**{"lanes": "3", "lanes:forward": "2", "bus:lanes:forward": "|designated"})[0][1:3],
            (2, 1),
        )
        self.assertEqual(parse(**{"lanes": "3", "lanes:forward": "2"})[1][1], 1)
        self.assertEqual(parse(access="no", bus="yes")[0][1:4], (1, 1, True))
        self.assertEqual(parse(**{"oneway": "yes", "oneway:bus": "no"})[1][1:4], (1, 1, True))

    def test_shared_nodes_restriction_continuity_and_signal(self):
        with tempfile.TemporaryDirectory() as d:
            folder = Path(d)

            def way(i, nodes, properties=""):
                return (
                    f'<way id="{i}">'
                    + "".join(f'<nd ref="{n}"/>' for n in nodes)
                    + '<tag k="highway" v="primary"/>'
                    + properties
                    + "</way>"
                )

            pts = [(0, 0), (0, 1), (0, 2), (1, 2), (1, 1), (-1, 1), (2, 1)]
            data = '<osm version="0.6">' + "".join(
                f'<node id="{i}" lat="{48 + y / 100}" lon="{2 + x / 100}">'
                + (
                    '<tag k="highway" v="traffic_signals"/><tag k="traffic_signals:direction" v="forward"/>'
                    if i == 3
                    else ""
                )
                + "</node>"
                for i, (y, x) in enumerate(pts, 1)
            )
            one = '<tag k="oneway" v="yes"/>'
            data += (
                way(11, [1, 2], one + '<tag k="lanes" v="3"/>')
                + way(12, [2, 3], one)
                + way(13, [3, 4])
                + way(14, [3, 5, 4])
                + way(15, [4, 1], one)
                + way(16, [6, 7])
            )
            data += '<relation id="21"><member type="way" ref="12" role="from"/><member type="node" ref="3" role="via"/><member type="way" ref="13" role="to"/><tag k="type" v="restriction"/><tag k="restriction" v="no_right_turn"/></relation></osm>'
            source = folder / "map.osm"
            source.write_text(data)
            meta = compile_roads(source, folder)
            r = roads(folder)
            self.assertEqual(meta["signals"], 1)
            self.assertEqual(r.lanes[r.way == 12].item(), 3)
            self.assertTrue(r.continued[r.way == 12].item())
            self.assertEqual(r.control[r.way == 12].item(), 1)
            self.assertTrue(np.all(r.control[r.way == 13] == 0))
            self.assertEqual(np.count_nonzero(r.way == 16), 2)
            # The restricted direct turn must be bypassed through way 14.
            route = Router(r, 1).route([[0, 3]])
            self.assertTrue(route["ok"][0])
            np.testing.assert_array_equal(r.way[route["path"]], [11, 12, 14])


class Queues(unittest.TestCase):
    def simulate(self, when, active, phase=-1, headway=10):
        return load(
            np.array([0], dtype="i4"),
            np.array([0, 1]),
            np.zeros(len(when), dtype="i4"),
            np.asarray(when, dtype="i4") + START,
            np.array([1], dtype="i4"),
            np.array([float(headway)]),
            np.array([float(phase)]),
            5,
            80.0,
            active,
        )

    def test_signal_excludes_ordinary_red_delay(self):
        duration, volume, delay = self.simulate([40], 1, phase=0)
        self.assertEqual(duration[0], 40)
        self.assertEqual(volume.sum(), 5)
        self.assertAlmostEqual(delay.sum(), 0)

    def test_flow_carry_and_probes(self):
        a = [BIN - 3] * 3
        t, v, area = self.simulate(a, 3)
        np.testing.assert_array_equal(t, [1, 11, 21])
        self.assertEqual(v[0, 0], 15)
        self.assertGreater(area[0, 1], 0)
        self.assertAlmostEqual(area.sum() * BIN, 200, places=3)
        probe, v2, a2 = self.simulate(a, 1)
        np.testing.assert_array_equal(probe, [1, 11, 11])
        self.assertEqual(v2.sum(), 5)
        self.assertEqual(a2.sum(), 0)

    def test_green_window_discharge_and_multiple_lanes(self):
        first = self.simulate([38, 38, 38], 3, phase=0)[0]
        np.testing.assert_array_equal(first, [1, 51, 61])
        slow = self.simulate([10] * 4, 4, headway=10)[0]
        fast = self.simulate([10] * 4, 4, headway=5)[0]
        self.assertGreater(slow[-1], fast[-1])

    def test_bus_lane_and_trip_recovery(self):
        g = np.zeros((3, 8), dtype="i4")
        g[:, 0] = [START, START + 100, START + 200]
        g[:, 1] = g[:, 0] + 90
        g[2, 4] = 1
        change = np.zeros((2, 24), dtype="f4")
        change[:, 0] = 100
        h = shift(
            g,
            np.arange(3),
            np.array([0, 1, 1]),
            np.array([0, 1]),
            np.array([0, 1, 2]),
            np.array([0, 1]),
            change,
        )
        np.testing.assert_array_equal(h[:, 0] - g[:, 0], [0, 100, 0])
        np.testing.assert_array_equal(h[:, 1] - g[:, 1], [100, 95, 0])

    def test_delayed_arrival_and_missed_transfer(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            fixture(folder / "template.zip")
            compile_feed(folder / "template.zip", folder / "net")
            with TransitNetwork(folder / "net") as n:
                p = route(
                    n,
                    "2027-01-05",
                    n._positions,
                    [[1, 2, 0, i, 7 * 3600 + 58 * 60] for i in (2, 4)],
                    weight=5,
                    radius=10,
                )
                w = Workdays(n, p, {})
                g = p.graph.copy()
                base = board(w, w.chosen)
                for before, after in zip(base, board(w, w.chosen, g)):
                    np.testing.assert_array_equal(before, after)
                # First vehicle gets delayed beyond its transfer. Another
                # vehicle now overtakes it in the global departure order.
                g[g[:, 4] == g[p.legs[0, 0], 4], 0:2] += 180
                after = board(w, w.chosen, g)
                self.assertEqual(after[0][0] - base[0][0], 180)
                self.assertEqual(after[2][1], 1)
                self.assertEqual(after[0][1] - base[0][1], 600)
                self.assertGreaterEqual(after[4].min(), 0)


class SavedExperiment(unittest.TestCase):
    """Check the local paired results when a street run is available."""

    def test_accounting_and_fixed_first_day(self):
        import json

        from citysim.gtfs.choices import CAR
        from citysim.streets import ROOT

        run = ROOT / "impact"
        if not (run / "report.json").is_file():
            self.skipTest("No local street results")
        d = json.loads((run / "report.json").read_text())
        weight = d["paths"]["weight"]
        with np.load(run / "people.npz") as z:
            self.assertEqual(d["added_car_trips"], int((z["choice"] == CAR).sum()) * weight)
            self.assertEqual(d["background"], len(z["driver_delta"]) * weight)
            self.assertAlmostEqual(d["seconds"], float(z["driver_delta"].mean()), places=2)
            for side in ("before", "after"):
                self.assertEqual(d[side]["missed"], int((z["missed_" + side] > 0).sum()) * weight)
            self.assertTrue(np.all(z["lag"] >= 0))
        self.assertEqual(d["late_trips"], sum(r["late"] for r in d["lines"]))
        if d["days"]:
            self.assertEqual(d["days"][0]["choices"], 0)
        for row in d["days"]:
            self.assertEqual(
                row["feedback"]["added_car_trips"] - row["control"]["added_car_trips"],
                row["to_car"] - row["from_car"],
            )
            for side in ("control", "feedback"):
                x = row[side]
                self.assertEqual(x["requests"], x["arrived"] + x["stranded"] + x["no_route"])
