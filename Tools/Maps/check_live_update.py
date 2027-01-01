"""Fast, offline checks for atomic publication and calendar matching."""
import datetime as dt
import json
import tempfile
import gzip
import unittest
from pathlib import Path
from unittest.mock import patch

from bs4 import BeautifulSoup
import live_update as updater
import update_boats


class RefreshTests(unittest.TestCase):
    def test_calendar(self):
        day=dt.date(2026,12,30)
        page=BeautifulSoup("Du 2 novembre 2026 au 31 mars 2027 Du lundi au jeudi 10:00 à 17:00 "
                           "Du vendredi au dimanche 10:00 à 19:00","html.parser")
        rows=update_boats.shuttle(page,day)
        self.assertEqual(rows[day][-1],1020)
        self.assertEqual(rows[day+dt.timedelta(days=2)][-1],1140)
        self.assertFalse(update_boats.shuttle(page,dt.date(2027,4,1)))
        self.assertFalse(update_boats.pdf_days("No dates",day))
        self.assertEqual(update_boats.pdf_days("Du 1 décembre 2026 au 1 janvier 2027 "
                         "Départs tous les jours : 10h00 11h00 12h00 13h00",day)[day],[600,660,720,780])

    def test_tunnel_survey(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder=Path(tmp)
            files=updater.FILES["map"]
            self.assertEqual(files[-2:],["5.roads","5.fit"])
            row=dict(sizes=[],checks=[])
            for name in files:
                if name in ("5.roads","5.fit"):
                    self.assertTrue(updater.valid(folder,"map",row))
                path=folder/name
                path.write_bytes(name.encode())
                if name in ("5.roads","5.fit"):
                    self.assertFalse(updater.valid(folder,"map",row))
                row["sizes"].append(path.stat().st_size)
                row["checks"].append(updater.checksum(path))
            self.assertTrue(updater.valid(folder,"map",row))
            path.write_bytes(b"corrupt")
            self.assertFalse(updater.valid(folder,"map",row))
            path.unlink()
            self.assertFalse(updater.valid(folder,"map",row))

    def test_current_map_upgrades_offline(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            old=root/"map-123"
            old.mkdir()
            stamp=str(dt.datetime.now(updater.ZONE).date()-dt.timedelta(days=1))
            row=dict(id="map",folder=old.name,stamp=stamp,sizes=[],checks=[])
            for name in updater.FILES["map"][:-1]:
                path=old/name
                path.write_bytes(name.encode())
                row["sizes"].append(path.stat().st_size)
                row["checks"].append(updater.checksum(path))
            state=root/"state.json"
            state.write_text(json.dumps(dict(entries=[row])))
            def fit(folder,city):
                self.assertEqual((folder/"5.city").read_bytes(),b"5.city")
                (folder/f"{city}.fit").write_bytes(b"geometry")
            with patch.object(updater,"JOBS",{"map":30}),patch("fit_blocks.prepare",fit),patch.object(updater,"compile_job") as fetch:
                updater.run(root,root)
                fetch.assert_not_called()
            result=json.loads(state.read_text())["entries"][0]
            self.assertEqual(result["stamp"],stamp)
            self.assertNotEqual(result["folder"],old.name)
            self.assertTrue(updater.valid(root/result["folder"],"map",result))

    def test_fit_version(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder=Path(tmp)
            fit=folder/"5.fit"
            self.assertTrue(updater.street_fit_due(folder))
            fit.write_bytes(gzip.compress(b"FIT1"))
            self.assertTrue(updater.street_fit_due(folder))
            fit.write_bytes(gzip.compress(b"FIT2"))
            self.assertFalse(updater.street_fit_due(folder))

    def test_atomic(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            def prepare(job,work,out,old,seed,today):
                for name in updater.FILES[job]:
                    (out/name).write_bytes(b"verified")
                return "sample"
            def failed(job,work,out,old,seed,today):
                (out/updater.FILES[job][0]).write_bytes(b"broken")
                raise OSError("loss of connection")
            def entry(job):
                return next(r for r in json.loads((root/"state.json").read_bytes())["entries"] if r["id"]==job)

            with patch.object(updater,"compile_job",side_effect=prepare):
                updater.run(root,root,list(updater.JOBS))
            before=entry("bikes")
            folder=root/before["folder"]
            self.assertTrue(updater.valid(folder,"bikes",before))
            with patch.object(updater,"compile_job",side_effect=failed) as calls, patch.object(updater.traceback,"print_exc"):
                updater.run(root,root)
                calls.assert_not_called()
                updater.run(root,root,["bikes"])
                self.assertEqual(entry("bikes")["folder"],before["folder"])
                self.assertTrue(updater.valid(folder,"bikes",before))
                self.assertEqual(entry("bikes")["issue"],"OSError")
                self.assertFalse(list(root.glob(".stage-*")))
                updater.run(root,root)
                self.assertEqual(calls.call_count,1)
            (folder/"ParisVelib.bin").write_bytes(b"corrupt!")
            with patch.object(updater,"compile_job",side_effect=prepare) as calls:
                updater.run(root,root)
                self.assertEqual(calls.call_count,1)
                self.assertNotEqual(before["folder"],entry("bikes")["folder"])


if __name__=="__main__":
    unittest.main()
