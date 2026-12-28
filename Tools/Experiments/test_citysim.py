import json
import os
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from citysim import Lab, SimulationError, Snapshot
from citysim.data import ParisGrid, convert, download
from citysim.scale import recommend
from citysim.lab import ROOT


class Library(unittest.TestCase):
    def test_tax_band_deltas(self):
        def branch(amount):
            frame = {"stats": {"Taxes": {"Low": amount, "Offices": 6}, "Gdp": 1200}, "day": 3}
            return Snapshot(json.dumps({"parent": "city", "build": "a", "checkpoints": [frame], "history": [frame]}))

        test = branch(3)
        self.assertEqual(test.compare(branch(5)), {"Taxes.Low": -2, "Taxes.Offices": 0, "Gdp": 0})
        self.assertEqual(test.history[0]["Taxes.Low"], 3)
        self.assertEqual(test.data["checkpoints"][0]["stats"]["Taxes"]["Low"], 3)

    def test_zone_demand_deltas(self):
        def branch(value):
            demand = {"Homes": {"x": value, "y": 75}, "Offices": {"x": 50}}
            frame = {"stats": {"Demand": demand}, "day": 3}
            return Snapshot(json.dumps({"parent": "city", "build": "a", "checkpoints": [frame], "history": [frame]}))

        test = branch(61)
        self.assertEqual(test.compare(branch(51)), {
            "Demand.Homes.x": 10, "Demand.Homes.y": 0, "Demand.Offices.x": 0,
        })
        self.assertEqual(test.history[0]["Demand.Homes.y"], 75)
        self.assertEqual(test.data["checkpoints"][0]["stats"]["Demand"]["Homes"]["x"], 61)

    def test_scale_budget(self):
        rows = [dict(agents=n, threads=3, peak_rss_mib=m, median_ms=t, build="x")
                for n, m, t in [(1000,100,5), (10000,200,25)]]
        self.assertEqual(recommend(rows,cpu_threads=8,ram_mib=500,max_step_ms=30,parallel=2)["agents"],1000)
        self.assertIsNone(recommend(rows,cpu_threads=3,ram_mib=500,max_step_ms=30))

    def test_coordinates_and_rejections(self):
        grid = ParisGrid()
        self.assertEqual(grid.project(48.859,2.326),(4088.,4088.))
        coords = {"lat":48.859,"lon":2.326}
        hit = dict(geo_point_2d=coords,id_gares=1,nom_gares="Test",mode="METRO",res_com="A",idrefligc="B")
        tile, distance = grid.road(**coords)
        self.assertEqual(grid.kind[tile],1)
        self.assertLessEqual(distance,64)
        with tempfile.TemporaryDirectory() as folder:
            raw = Path(folder) / "source.json"
            raw.write_text(json.dumps(dict(source="stations",rows=[hit, {}, dict(hit,geo_point_2d=dict(lat=0,lon=0))])))
            result = convert(raw, Path(folder)/"tiles.json",grid)
            self.assertEqual(result["counts"],dict(matched=1,invalid=1,outside=1))
            self.assertEqual(result["records"][0]["tile"],tile)

    def test_reject_invalid_hour(self):
        with patch("citysim.data._get") as fetch:
            with self.assertRaises(ValueError):
                download("traffic","unused","2025-10-10T15:45:00Z")
            fetch.assert_not_called()

    def test_action_validation(self):
        snap = Snapshot("{}")
        scenario = snap.fork()
        with self.assertRaises(ValueError):
            scenario.change("tax",value=5, typo=0)
        with self.assertRaises(ValueError):
            scenario.add_station(0,512**2)
        with self.assertRaises(ValueError):
            scenario.rider_weight(0)
        with self.assertRaises(ValueError):
            scenario.headway(4,2)
        self.assertEqual(scenario._changes, ())


@unittest.skipUnless(os.getenv("CITYSIM_INTEGRATION"),"set CITYSIM_INTEGRATION=1 for Unity")
class Worker(unittest.TestCase):
    def test_replay_parallel_and_load(self):
        lab = Lab()
        root = lab.snapshot("paris", warmup=1)
        self.assertTrue(root.rail[0]["active"])
        original = root.id
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "baseline.json"
            root.save(path)
            root = Snapshot.load(path)
            path.write_text(path.read_text().replace('"region": 5','"region": 6'))
            with self.assertRaises(ValueError):
                Snapshot.load(path)
        batch = lab.parallel(dict(control=root.fork(), twin=root.fork(),
                                  weighted=root.fork().rail_seats(0,5).rider_weight(5),
                                  one=root.fork().rail_seats(0,1), pass_only=root.fork().policy("transit_pass",True)),days=2)
        control = batch["control"]
        self.assertEqual(control.id,batch["twin"].id)
        self.assertEqual(original,root.id)
        self.assertGreater(batch["weighted"].compare(control)["unassignedLegs"],0)
        self.assertEqual(batch["weighted"].metrics["waitingSeconds"],batch["one"].metrics["waitingSeconds"])
        self.assertEqual(batch["weighted"].metrics["transitLegs"],control.metrics["transitLegs"])
        self.assertGreater(batch["pass_only"].compare(control)["TransitRiders"],0)
        self.assertEqual(control.metrics["day"],3)
        self.assertEqual(control.metrics["boardedLegs"]+control.metrics["unassignedLegs"],control.metrics["transitLegs"])
        with self.assertRaises(ValueError):
            control.compare(root)
        with self.assertRaises(ValueError):
            control.compare(lab.run(root.fork(),1))
        with self.assertRaises(SimulationError):
            lab.run(root.fork().add_station(0,root.rail[0]["stops"][0]))
        extended = lab.run(control.fork().headway(0,4),1)
        lab.replay(extended)
        self.assertEqual(extended.rail[0]["minutes"],4)


if __name__ == "__main__":
    unittest.main()
