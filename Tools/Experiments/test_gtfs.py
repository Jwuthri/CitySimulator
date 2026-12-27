"""Run offline, with extra checks when the original regional network is available."""

import json
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile

from citysim.data import ParisGrid
from citysim.gtfs import HOME, TransitNetwork, compile_feed
from citysim.gtfs.demand import coordinates, trip_loads
from citysim.gtfs.viewer import api


def fixture(path):
    # A late train on Tuesday connects to a Wednesday-only bus. The faster
    # departure leaves a minute too early for the published transfer.
    with ZipFile(path, "w") as z:
        z.writestr("agency.txt", "agency_id,agency_name\nI,Test\n")
        z.writestr(
            "routes.txt",
            """route_id,agency_id,route_short_name,route_long_name,route_type,route_color
R,I,A,Suburban,2,123456
B,I,91,Crosstown,3,000000
""",
        )
        z.writestr(
            "stops.txt",
            """stop_id,stop_name,stop_lat,stop_lon,location_type,parent_station
s,Départ,48.8,2.3,1,
a,Départ,48.8,2.3,0,s
x,Arrival,48.8,2.4,0,
y,Change,48.8,2.402,0,
b,Destination,48.8,2.5,0,
m,Middle,48.8,2.35,0,
""",
        )
        z.writestr(
            "calendar.txt",
            """service_id,monday,tuesday,wednesday,thursday,friday,saturday,sunday,start_date,end_date
daily,1,1,1,1,1,1,1,20270105,20270107
""",
        )
        z.writestr(
            "calendar_dates.txt",
            """service_id,date,exception_type
daily,20270106,2
extra,20270106,1
""",
        )
        z.writestr(
            "trips.txt",
            """route_id,trip_id,service_id,direction_id
R,night,daily,0
B,miss,extra,0
B,connect,extra,0
B,book,extra,0
""",
        )
        z.writestr(
            "transfers.txt", "from_stop_id,to_stop_id,transfer_type,min_transfer_time\nx,y,2,120\n"
        )
        z.writestr(
            "stop_times.txt",
            """trip_id,stop_sequence,stop_id,arrival_time,departure_time,pickup_type,drop_off_type,start_pickup_drop_off_window,end_pickup_drop_off_window
night,3,x,24:10:00,24:10:00,1,0,,
night,2,m,24:03:00,24:03:00,1,1,,
night,1,a,24:01:00,24:01:00,0,1,,
miss,1,y,00:11:00,00:11:00,0,1,,
miss,2,b,00:17:00,00:17:00,1,0,,
connect,1,y,00:13:00,00:13:00,0,1,,
connect,2,b,00:19:00,00:19:00,1,0,,
book,1,y,,,2,2,07:00:00,09:00:00
""",
        )


class Timetable(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        folder = tempfile.TemporaryDirectory()
        cls.addClassCleanup(folder.cleanup)
        cls.path = Path(folder.name)
        fixture(cls.path / "input.zip")
        compile_feed(cls.path / "input.zip", cls.path / "network")
        cls.net = TransitNetwork(cls.path / "network")
        cls.addClassCleanup(cls.net.close)

    def test_increasing_service_day_and_exceptions(self):
        n = self.net
        self.assertEqual(n.departures("depart", "2027-01-05", "23:50", "24:10")[0]["time"], "24:01:00")
        self.assertEqual(n.departures("s", "2027-01-06", "00:00", "00:02")[0]["service"], "2027-01-05")
        self.assertEqual(n.departures("s", "2027-01-07", "00:00", "00:02"), [])
        self.assertEqual(n.departures("y", "2027-01-05"), [])
        self.assertEqual(n.headways("y", "2027-01-06", "00:00", "01:00")[0]["intervals_seconds"], [120])
        self.assertEqual(n.windows("y", "2027-01-06")[0]["start"], "07:00:00")
        self.assertEqual(n.departures("y", "2027-01-06", "07:00", "09:00"), [])
        self.assertEqual(n.departures("y", "2027-01-06", "00:11", "00:13")[0]["trip"], "miss")
        with self.assertRaises(ValueError):
            n.departures("s", "2027-01-08")
        with self.assertRaises(FileExistsError):
            compile_feed(self.path / "input.zip", self.path / "network")

    def test_platform_rules_overnight(self):
        n = self.net
        r = n.journey("s", "b", "2027-01-05", "23:58")
        self.assertEqual((r["arrival"], r["seconds"]), ("24:19:00", 1260))
        self.assertEqual([l["trip"] for l in r["legs"]], ["night", "connect"])
        self.assertEqual([l["service"] for l in r["legs"]], ["2027-01-05", "2027-01-06"])
        self.assertEqual(r["legs"][1]["transfer_seconds"], 120)
        self.assertEqual(r["legs"][1]["wait_seconds"], 60)
        self.assertEqual(n.journey("s", "b", "2027-01-06", "00:00")["arrival"], "00:19:00")
        self.assertIsNone(n.journey("s", "b", "2027-01-06", "00:00", closed_routes=["B"]))
        self.assertIsNone(n.journey("s", "m", "2027-01-06", "00:00"))
        self.assertIsNone(n.journey("m", "x", "2027-01-06", "00:00"))
        self.assertIsNone(n.journey("s", "b", "2027-01-06", "00:02"))
        self.assertIsNone(n.journey("s", "b", "2027-01-06", "00:00", horizon=15))

    def test_representatives_preserve_timetable(self):
        r = self.net.journey("s", "b", "2027-01-06", "00:00")
        legs = r["legs"]
        self.assertEqual((legs[0]["board_sequence"], legs[0]["alight_sequence"]), (1, 3))
        partial = {"legs": [dict(legs[0], board_sequence=2)]}
        rows = trip_loads([r] * 200 + [partial], rider_weight=5, capacities={"R": 1000})
        train, bus = rows
        self.assertEqual(train["whole_representatives"], 200)
        self.assertEqual(train["peak_after_sequence"], 2)
        self.assertEqual(train["peak_excess_passengers"], 5)
        self.assertEqual(bus["peak_passengers"], 1000)
        self.assertIsNone(bus["capacity"])
        self.assertEqual(r, self.net.journey("s", "b", "2027-01-06", "00:00"))

    def test_access_and_projection(self):
        r = self.net.journey((48.8, 2.3001), (48.8, 2.5), "2027-01-06", "00:00")
        self.assertEqual((r["access_seconds"], r["egress_seconds"]), (6, 0))
        self.assertIsNone(self.net.journey((49.0, 2.0), "b", "2027-01-06", "00:00"))
        grid = ParisGrid()
        for tile in (0, 20015, 512**2 - 1):
            x, y = grid.project(*coordinates(tile))
            self.assertAlmostEqual(x, tile % 512 * 16)
            self.assertAlmostEqual(y, tile // 512 * 16)


manifest = HOME / "network/manifest.json"
pinned = "d130a51b79f031bab35e7d941231e2fe02c316e20d6c73c3e04a21a41f1dea96"


@unittest.skipUnless(
    manifest.exists() and json.loads(manifest.read_text())["sha256"] == pinned,
    "requires the December 2026 IDFM feed",
)
class Regional(unittest.TestCase):
    day = "2027-01-05"

    @classmethod
    def setUpClass(cls):
        cls.net = TransitNetwork()
        cls.addClassCleanup(cls.net.close)

    def test_five_modes_and_peak_departures(self):
        for route, mode in [
            ("C01371", "metro"),
            ("C01743", "rer"),
            ("C01736", "train"),
            ("C01122", "bus"),
            ("C01390", "tram"),
        ]:
            line = self.net.line("IDFM:" + route, self.day)
            self.assertEqual(line["mode"], mode)
            self.assertTrue(line["shapes"] and line["stops"] and line["trips"])
        lines = self.net.headways("IDFM:71264", self.day, "08:00", "09:00", "IDFM:C01371")
        self.assertEqual(
            {l["direction"]: (l["count"], l["median_seconds"]) for l in lines},
            {0: (36, 100), 1: (37, 95)},
        )
        with self.assertRaises(ValueError):
            self.net.platform_ids("Châtelet")

    def test_suburban_journey_and_closure(self):
        q = {"origin": "IDFM:73721", "destination": "IDFM:463564", "day": self.day, "time": "08:20"}
        r = api(self.net, "/journey", q)
        self.assertEqual(r["arrival"], "09:13:21")
        self.assertEqual([l["line"] for l in r["legs"]], ["C", "N", "6", "5"])
        self.assertTrue(all(l["points"] for l in r["legs"]))
        closed = api(self.net, "/journey", dict(q, close="IDFM:C01727"))
        self.assertEqual(closed["legs"][0]["line"], "6202")
        self.assertEqual(closed["seconds"] - r["seconds"], 110)


if __name__ == "__main__":
    unittest.main()
