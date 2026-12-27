"""Offline synthetic boarding tests plus a replay of the local Paris experiments."""

import json
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile

import numpy as np
from citysim.gtfs import HOME, TransitNetwork, compile_feed
from citysim.gtfs.assignment import Plans, route
from citysim.gtfs.capacity import Boarding
from citysim.gtfs.census import read_flows, systematic
from citysim.gtfs.commute import compare
from citysim.gtfs.importer import seconds


def fixture(path):
    # First vehicle has a mid-trip stop. The second train skips our destination,
    # another doesn't allow alighting, and the last connects to a later bus.
    with ZipFile(path, "w") as z:
        z.writestr("agency.txt", "agency_id,agency_name\nI,Fleet\n")
        z.writestr(
            "routes.txt",
            "route_id,agency_id,route_short_name,route_long_name,route_type,route_color\nR,I,A,Train,2,999999\nB,I,90,Bus,3,888888\n",
        )
        z.writestr(
            "calendar_dates.txt", "service_id,date,exception_type\nweekday,20270105,1\nnext,20270106,1\n"
        )
        z.writestr(
            "stops.txt",
            "stop_id,stop_name,stop_lat,stop_lon,location_type\n"
            + "".join(f"{s},{s},48.8,2.{i},0\n" for i, s in enumerate("AMXYBZ", 1)),
        )
        z.writestr(
            "transfers.txt", "from_stop_id,to_stop_id,transfer_type,min_transfer_time\nX,Y,2,120\n"
        )
        z.writestr(
            "trips.txt",
            "route_id,trip_id,service_id,direction_id\nR,first,weekday,0\nR,skip,weekday,0\nR,no_drop,weekday,0\nR,next,weekday,0\nB,bus,weekday,0\nB,later,weekday,0\nR,night,weekday,0\nR,early,next,0\n",
        )
        calls = ["trip_id,stop_id,stop_sequence,arrival_time,departure_time,pickup_type,drop_off_type"]
        for trip, stopnames, times in [
            ("first", "AMX", ["08:00", "08:04", "08:10"]),
            ("skip", "AZ", ["08:01", "08:12"]),
            ("no_drop", "AX", ["08:02", "08:13"]),
            ("next", "AMX", ["08:05", "08:09", "08:15"]),
            ("bus", "YB", ["08:12", "08:20"]),
            ("later", "YB", ["08:22", "08:30"]),
            ("night", "AX", ["23:57", "24:03"]),
            ("early", "AX", ["00:04", "00:09"]),
        ]:
            for i, (stop, t) in enumerate(zip(stopnames, times)):
                calls.append(f"{trip},{stop},{i + 1},{t},{t},0,{int(trip == 'no_drop')}")
        z.writestr("stop_times.txt", "\n".join(calls) + "\n")


class PassengerTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        tmp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(tmp.cleanup)
        folder = Path(tmp.name)
        fixture(folder / "input.zip")
        compile_feed(folder / "input.zip", folder / "net")
        cls.n = TransitNetwork(folder / "net")
        cls.addClassCleanup(cls.n.close)

    def plans(self, rows, **kwargs):
        points = np.array([(48.8, 2.1 + i * 0.1) for i in range(6)] + [(0.0, 0.0)])
        # Use the source coordinates exactly to avoid rounding arrival seconds.
        points[:6] = self.n._positions
        requests = [[75101, 92050, a, b, seconds(at)] for a, b, at in rows]
        return route(self.n, "2027-01-05", points, requests, radius=50, weight=5, workers=2, **kwargs)

    def test_queue_fifo_denials_misses_and_next_train(self):
        p = self.plans([(0, 4, "07:58"), (0, 4, "07:57"), (0, 4, "08:03")])
        b = Boarding(self.n, p, {"R": 5})
        self.assertEqual(b.passenger(1)["arrival"], "08:20:00")
        r = b.passenger(0)
        self.assertEqual(r["arrival"], "08:30:00")
        self.assertEqual(r["delay_seconds"], 600)
        self.assertEqual(r["wait_seconds"], 720)
        self.assertEqual(r["legs"][0]["actual"]["trip"], "next")
        self.assertEqual(r["legs"][0]["denied"][0]["trip"], "first")
        self.assertTrue(r["legs"][1]["missed"])
        self.assertEqual(r["legs"][1]["actual"]["trip"], "later")
        self.assertEqual(b.passenger(2)["status"], "stranded")
        self.assertEqual(b.summary()["passengers_denied"], 10)
        self.assertEqual(b.summary()["missed_connections"], 5)
        self.assertEqual(b.summary()["stranded"], 5)
        self.assertLessEqual(b.load.max(), 5)
        c = Boarding(self.n, p, {"R": 10})
        self.assertEqual(c.passenger(0)["delay_seconds"], 0)
        self.assertEqual(c.passenger(2)["arrival"], "08:30:00")
        self.assertEqual(c.summary()["denied_boardings"], 0)
        np.testing.assert_array_equal(p.arrivals, c.arrival)

    def test_capacity_released_and_unreachable_excluded(self):
        p = self.plans([(0, 1, "07:50"), (1, 2, "07:59"), (6, 4, "07:59"), (5, 4, "07:59")])
        b = Boarding(self.n, p, {"R": 5})
        self.assertEqual(
            [b.passenger(i)["status"] for i in range(4)],
            ["arrived", "arrived", "no_access", "no_itinerary"],
        )
        self.assertEqual(b.passenger(1)["legs"][0]["actual"]["trip"], "first")
        run = b.vehicle("first", "2027-01-05")
        self.assertEqual(run["calls"][1]["alighted"], 5)
        self.assertEqual(run["calls"][1]["boarded"], 5)
        self.assertEqual(run["calls"][1]["load"], 5)
        self.assertEqual(b.summary()["passengers_denied"], 0)
        self.assertEqual(b.summary()["boardings"], 10)
        with self.assertRaises(ValueError):
            Boarding(self.n, p, {"R": 0})
        with self.assertRaises(ValueError):
            Boarding(self.n, p, {"other": 10})

    def test_repeat_counts_and_expiry(self):
        p = self.plans([(0, 2, "07:50")] * 3)
        b = Boarding(self.n, p, {"R": 5})
        self.assertEqual(b.summary()["denied_boardings"], 15)
        self.assertEqual(b.summary()["passengers_denied"], 10)
        self.assertEqual(len(b.passenger(2)["legs"][0]["denied"]), 2)
        short = self.plans([(0, 2, "07:50")] * 2, grace=2)
        self.assertEqual(Boarding(self.n, short, {"R": 5}).passenger(1)["status"], "stranded")

    def test_overnight_and_archive(self):
        p = self.plans([(0, 2, "23:55")] * 2)
        with tempfile.TemporaryDirectory() as tmp:
            d = Path(tmp)
            p.save(d / "test.npz")
            loaded = Plans.load(self.n, d / "test.npz")
            b = Boarding(self.n, loaded, {"R": 5})
            b.save(d / "baseline")
            a = Boarding.load(self.n, loaded, d / "baseline")
            self.assertEqual(a.passenger(1), b.passenger(1))
            self.assertEqual(a.passenger(1)["arrival"], "24:09:00")
            self.assertEqual(a.passenger(1)["legs"][0]["actual"]["service"], "2027-01-06")
            Boarding(self.n, p, {"R": 10}).save(d / "double")
            diff = compare(d / "baseline", d / "double")
            self.assertEqual(diff["earlier"], 5)
            other = self.plans([(0, 2, "23:54")] * 2)
            Boarding(self.n, other).save(d / "different")
            with self.assertRaises(ValueError):
                compare(d / "baseline", d / "different")

    def test_weighted_census(self):
        with tempfile.TemporaryDirectory() as tmp:
            archive = Path(tmp) / "insee.zip"
            with ZipFile(archive, "w") as z:
                z.writestr(
                    "FD_MOBPRO_2022.csv",
                    "COMMUNE;ARM;DCLT;IPONDI;TRANS;REGION;REGLT\n75056;75101;92050;4.8;6;11;11\n75056;75101;92050;2;5;11;11\n01001;ZZZZZ;75101;1;6;84;11\n",
                )
            f, h, j, t = read_flows(archive, {"75101", "92050"})
            self.assertEqual(f["75101", "92050"], [6.8, 4.8])
            self.assertEqual(t["internal_transit"], 4.8)
            self.assertEqual(t["inbound"], 1)
            self.assertEqual(j["75101"], 1)
            self.assertEqual(h["75101"], 6.8)
        x = systematic([4.8, 0.2, 10], 5, np.random.default_rng(1))
        self.assertEqual(x.tolist(), [0, 2, 2])


@unittest.skipUnless(
    (HOME / "baseline/report.json").exists() and (HOME / "larger-buses/report.json").exists(),
    "run both capacity scenarios",
)
class RegionalReplay(unittest.TestCase):
    def test_conservation_and_causality(self):
        with TransitNetwork() as n:
            p = Plans.load(n, HOME / "morning.npz")
            for name in ("baseline", "larger-buses"):
                b = Boarding.load(n, p, HOME / name)
                s = b.summary()
                self.assertEqual(
                    s["arrived"] + s["no_access"] + s["no_itinerary"] + s["stranded"], s["passengers"]
                )
                self.assertEqual(int(b.refused.sum()) * b.weight, s["denied_boardings"])
                self.assertTrue(np.all(b.load <= b.capacity[p.graph[:, 5]]))
                x = b.arrival >= 0
                self.assertTrue(np.all(b.arrival[x] >= p.arrivals[x]))
                self.assertTrue(np.all(b.arrival[b.refused == 0] == p.arrivals[b.refused == 0]))
                self.assertTrue(np.all(b.refused[b.missed > 0] > 0))
                self.assertEqual(s, json.loads((HOME / name / "report.json").read_text())["summary"])


if __name__ == "__main__":
    unittest.main()
