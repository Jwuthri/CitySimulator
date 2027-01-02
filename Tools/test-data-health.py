"""Offline regressions for the public data checker."""

import csv
import importlib.util
import json
import os
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import requests

spec = importlib.util.spec_from_file_location("health", Path(__file__).with_name("check-data-health.py"))
health = importlib.util.module_from_spec(spec)
spec.loader.exec_module(health)


def response(payload, code=200):
    r = requests.Response()
    r.status_code = code
    r.url = "https://example.org"
    r._content = json.dumps(payload).encode()
    return r


class HealthTests(unittest.TestCase):
    def test_model_time(self):
        self.assertEqual(health.sample(2, [10, 10000], 90, at=100)["status"], "success")
        self.assertEqual(health.sample(2, [10, 10000], 90, at=101)["status"], "stale")
        self.assertEqual(health.sample(1, [10000], 90, at=101)["status"], "invalid")
        self.assertEqual(health.sample(0, [], 90, at=101)["status"], "empty")

    def test_charging_coverage(self):
        ev = health.paris_charging
        sites = json.loads(ev.OUTPUT.read_text())["sites"]
        rows = [dict(id_pdc=port, statut_pdc="Disponible", last_updated=health.iso(100))
                for site in sorted(sites, key=ev.inside, reverse=True) for port in site["ids"]]
        def probe():
            with patch.object(requests, "get", return_value=response(rows)), patch.object(health.time, "time", return_value=1301):
                return health.direct(5, "charging", ev.LIVE)
        self.assertEqual(probe()["status"], "stale")
        rows[0]["last_updated"] = health.iso(101)
        rows[1]["last_updated"] = health.iso(1362)
        rows[2].update(last_updated=health.iso(1300), statut_pdc="Inconnu")
        result = probe()
        self.assertEqual(result["status"], "partial")
        self.assertIn("1/1620", result["detail"])
        rows[0]["last_updated"] = health.iso(1361)
        self.assertEqual(probe()["age_s"], -60)
        rows.append(rows[0])
        with self.assertRaises(ValueError):
            probe()

    def test_station_age(self):
        data = {"last_updated": 995, "data": {"stations": [{"last_reported": 300}]}}
        with (
            patch.object(requests, "get", return_value=response(data)),
            patch.object(health.time, "time", return_value=1000),
        ):
            result = health.direct(5, "bikes", "https://example.org")
        self.assertEqual(result["age_s"], 700)
        self.assertEqual(result["status"], "stale")

    def test_earlier_weeks(self):
        row = {"t_1h": "2026-12-19T02:00:00Z", "iu_ac": "4", "q": 3, "k": 2,
               "etat_barre": "Ouvert", "etat_trafic": "Fluide"}
        older = dict(row, t_1h="2026-12-12T02:00:00Z", iu_ac="5")
        url = "https://example.org/" + health.quote(row["t_1h"] + " " + older["t_1h"])
        rows = [row, older, row, dict(row, iu_ac="6", etat_barre="Fermé")]
        with patch.object(requests, "get", return_value=response(rows)):
            result = health.direct(5, "road_reference", url)
            self.assertEqual(result["status"], "scheduled")
            self.assertEqual(result["records"], 1)
            self.assertEqual(result["source_utc"], "2026-12-19T02:00:00+00:00")

    def test_bulletin_publication_limit(self):
        bulletin = response({})
        bulletin._content = b"<root><publicationTime>2027-01-01T00:00:00Z</publicationTime><situationRecord/></root>"
        with patch.object(requests, "get", return_value=bulletin), patch.object(health.time, "time") as clock:
            now = health.stamp("2027-01-01T00:00:00Z")
            clock.return_value = now + 1200
            self.assertEqual(health.direct(5, "national", "")["status"], "success")
            clock.return_value = now + 1801
            self.assertEqual(health.direct(5, "national", "")["status"], "stale")

    def test_rate_limit(self):
        with patch.object(requests, "get", return_value=response({}, 429)):
            result = health.inspect(6, "rain", "direct", health.direct, 6, "rain", "https://example.org")
        self.assertEqual(result["status"], "http_failure")
        self.assertIn("900", result["next_step"])
        self.assertEqual(result["requests"][0]["http"], 429)

    def test_timeout(self):
        with patch.object(requests, "get", side_effect=requests.Timeout):
            result = health.inspect(6, "rain", "direct", health.direct, 6, "rain", "https://example.org")
        self.assertEqual(result["status"], "network_failure")

    def test_no_credentials_or_recurrence_masking(self):
        with (
            patch.dict(
                os.environ,
                {"TIDEHAVEN_TICKETMASTER": "fake", "TIDEHAVEN_GTFS_RT_6": "https://example.org/fake"},
            ),
            patch.object(requests, "get", return_value=response({}, 503)) as get,
        ):
            (result,) = health.check(6, ["agenda"])
            self.assertEqual(get.call_count, 1)
            self.assertNotIn("fake", json.dumps(result))
            self.assertEqual(result["status"], "http_failure")
            self.assertEqual(result["records"], 0)

    def test_partial(self):
        result = health.classify(
            5,
            "service",
            "helper",
            {"status": "success", "records": 1},
            [{"http": 200}, {"http": 500}],
            "",
            "2027-01-01",
        )
        self.assertEqual(result["status"], "partial")

    def test_outage_does_not_mask_coverage(self):
        with (
            patch.dict(os.environ, {"TIDEHAVEN_GTFS_RT_6": "https://example.org/fake"}),
            patch.object(requests, "get", return_value=response({}, 503)),
        ):
            rows = [r for i in range(5, 13) for r in health.check(i, None)]
        self.assertEqual(len(rows), 105)
        self.assertEqual(len({(r["id"], r["feed"]) for r in rows}), 105)
        for row in rows:
            if row["requests"]:
                self.assertEqual(row["status"], "http_failure", row)
                self.assertNotIn("fake", json.dumps(row))
            else:
                self.assertIn(row["status"], ("scheduled", "archived", "unsupported"), row)

    def test_bundle_and_export(self):
        with (
            tempfile.TemporaryDirectory() as folder,
            patch.dict(os.environ),
            patch.object(requests, "get", side_effect=AssertionError) as get,
        ):
            rows = [r for i in range(5, 13) for r in health.check(i, ["timetable"])]
            get.assert_not_called()
            self.assertEqual(len(rows), 9)
            self.assertEqual(rows[-1]["status"], "unsupported")
            self.assertTrue(all(r["status"] in ("scheduled", "archived") for r in rows[:-1]))
            out = Path(folder)
            rows[0]["detail"] = "</script><script>alert(1)</script>"
            health.write_report(out, "test", rows)
            page = (out / "health.html").read_text()
            self.assertNotIn(rows[0]["detail"], page)
            self.assertNotIn("REPORT_JSON", page)
            self.assertEqual(json.loads((out / "health.json").read_text())["results"], rows)
            with (out / "health.csv").open() as f:
                self.assertEqual([r["status"] for r in csv.DictReader(f)], [r["status"] for r in rows])


if __name__ == "__main__":
    unittest.main()
