"""Deterministic feed checks. No key, network, or player data required."""
import datetime as dt
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0,str(Path(__file__).resolve().parent/"Maps"))
import live_pulse
import paris_events as events
from paris_history_events import history


class ParisEvents(unittest.TestCase):
    def test_paris_kickoff(self):
        card='<h2 class="sr-only">Paris Saint-Germain vs Lyon - Saturday</h2><time dateTime="2027-03-28T19:00:00.000Z">21:00</time>Parc des Princes'
        games=list(events.psg(card+card.replace("Parc des Princes","Away")+card.replace("dateTime","unknown")))
        self.assertEqual(len(games),1)
        game=games[0]
        self.assertEqual(dt.datetime.fromtimestamp(game["at"],events.PARIS).hour,21)
        self.assertFalse(live_pulse.near(5,game["lat"],game["lon"]))
        self.assertEqual(game["until"]-game["at"],115*60)

    def test_multiday_venue(self):
        page='<h3 class="event-agenda-card__title"><a>Festival</a></h3><div class="event-agenda-card__date">9, 10 et 11 avril 2027</div>'
        cards=list(events.stade(page))
        self.assertEqual([dt.datetime.fromtimestamp(c["at"],events.PARIS).day for c in cards],[9,10,11])
        self.assertTrue(all("est. time" in c["source"] for c in cards))

    def test_precise_and_citywide(self):
        record=dict(departement=dict(code="75"),type="manifestation",titre="Marche",debut="2027-01-01T12:00Z",
                    journeeEntiere=False,lat=48.864,lon=2.35,precision="adresse")
        event=events.mobilisation(record)
        self.assertEqual(event["kind"],"march")
        self.assertFalse(event["area"])
        self.assertEqual(event["until"]-event["at"],7200)
        record.update(precision="ville",type="greve",titre="Grève des enseignants")
        self.assertEqual(events.mobilisation(record)["kind"],"rally")
        record["titre"]="Grève du métro"
        self.assertEqual(events.mobilisation(record)["kind"],"strike")
        self.assertTrue(events.mobilisation(record)["area"])
        record["departement"]["code"]="80"
        self.assertIsNone(events.mobilisation(record))

    def test_idfm_lines_and_times(self):
        doc=dict(lines=[dict(id="l",mode="Metro",name="9"),dict(id="b",mode="Bus",name="9")],
                impactedObjects=[dict(id="l",disruptionIds=["s"]),dict(id="b",disruptionIds=["s"]),
                                 dict(id="stop",disruptionIds=["x"])],
                disruptions=[dict(id=id,title="Mouvement social",applicationPeriods=[
                    dict(begin="20270101T080000",end="20270101T103000")]) for id in ("s","x")])
        rows=list(events.prim_rows(doc))
        self.assertEqual(len(rows),1)
        self.assertEqual(rows[0]["line"],"M9")
        self.assertEqual(rows[0]["kind"],"strike")
        self.assertEqual(rows[0]["at"],events.stamp("2027-01-01T07:00:00Z"))
        self.assertEqual(rows[0]["until"]-rows[0]["at"],9000)

    def test_acled_history_only(self):
        row=dict(event_type="Riots",country="France",time_precision="1",geo_precision="2",
                 latitude="48.859",longitude="2.326",event_date="2023-06-30")
        rows=list(history([row,dict(row,country="Germany"),dict(row,latitude="45"),
                           dict(row,event_type="Protests",geo_precision="1")]))
        self.assertEqual([r["kind"] for r in rows],["riot","march"])
        self.assertTrue(all(r["historical"] for r in rows))
        self.assertEqual([r["area"] for r in rows],[True,False])

    def test_empty_and_failed_updates(self):
        with tempfile.TemporaryDirectory() as folder:
            dest=Path(folder)/"civic.json"
            for data in [[dict(at=123)],[]]:
                live_pulse.refresh(5,Path(folder),"civic",lambda _:dict(rows=data),0)
                self.assertEqual(json.loads(dest.read_bytes())["rows"],data)
            before=dest.read_bytes()
            with patch.object(events.requests,"get",side_effect=ConnectionError()):
                live_pulse.refresh(5,Path(folder),"civic",events.civic,0)
            self.assertEqual(dest.read_bytes(),before)


if __name__=="__main__":
    unittest.main()
