"""Offline health checks. --live also verifies both public feeds in memory."""
import datetime as dt
import json
import os
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
from zoneinfo import ZoneInfo

sys.path.insert(0, str(Path(__file__).resolve().parent / 'Maps'))
import paris_health as health
import live_pulse as pulse

LIVE = '--live' in sys.argv
if LIVE:
    sys.argv.remove('--live')


def row(day, rate=150):
    year, week, _ = day.isocalendar()
    return dict(dep='75', sursaud_cl_age_gene='Tous âges', date_complet=str(day),
                semaine=f'{year}-S{week:02d}', taux_passages_grippe_sau=rate)


def source(r):
    return lambda url, **kw: dict(results=[r])


class HealthTests(unittest.TestCase):
    day = dt.date(2026, 12, 21)
    clock = int(dt.datetime(2027, 1, 2, tzinfo=dt.timezone.utc).timestamp())

    def test_seed(self):
        p = json.loads(health.OUTPUT.read_text())
        self.assertEqual((p['department'], p['days'], p['weeks']), ('75', 2556, 156))
        self.assertEqual(len(p['calendar']), 84)
        self.assertEqual(len(p['fluMedian']), 12)
        self.assertTrue(all(.5 <= v <= 2 for v in p['calendar']))
        self.assertTrue(all(0 <= v <= 100000 for v in p['fluMedian']))
        self.assertAlmostEqual(p['dailyVisits'], 2089.806, 3)
        year = (dt.date(2023, 1, 1)+dt.timedelta(days=i) for i in range(365))
        annual = sum(p['calendar'][(d.month-1)*7+d.weekday()] for d in year)
        self.assertAlmostEqual(annual/365, 1, 5)

    def test_calibration(self):
        visits = [dict(date=str(dt.date(2017, 1, 1)+dt.timedelta(days=i)), dep='75', nb_passages=2000)
                  for i in range(2556)]
        weeks = [row(dt.date(2021, 1, 4)+dt.timedelta(weeks=i)) for i in range(156)]
        p = health.profile(visits, weeks)
        self.assertEqual(p['calendar'], [1]*84)
        self.assertEqual(p['fluMedian'], [150]*12)
        for v, w in [(visits[:-1], weeks), (visits[1:]+visits[-1:], weeks), (visits, weeks[1:])]:
            with self.assertRaises(ValueError):
                health.profile(v, w)

    def test_scope_and_validation(self):
        base = row(self.day)
        for key, value in [('dep', '92'), ('sursaud_cl_age_gene', '15-64 ans'), ('semaine', '2026-S50'),
                           ('date_complet', '2026-12-22')]:
            with self.assertRaises(ValueError):
                health.weekly(5, source({**base, key: value}), self.clock)
        for rate in [None, '100', True, -2, float('nan'), 100001]:
            with self.assertRaises(ValueError):
                health.weekly(5, source(row(self.day, rate)), self.clock)
        self.assertIsNone(health.weekly(6, None, self.clock))

    def test_reporting_weeks(self):
        for day in (dt.date(2026, 12, 7), dt.date(2026, 12, 28), dt.date(2027, 1, 4)):
            with self.assertRaises(ValueError):
                health.weekly(5, source(row(day)), self.clock)
        doc = health.weekly(5, source(row(self.day, 0)), self.clock)
        self.assertEqual(doc['rows'][0]['value'], 0)
        self.assertEqual(doc['observed'], int(dt.datetime(2026, 12, 20, 23, tzinfo=dt.timezone.utc).timestamp()))

    def test_dst(self):
        zone = ZoneInfo('Europe/Paris')
        for monday, hours in [(dt.date(2026, 3, 23), 167), (dt.date(2026, 10, 19), 169)]:
            now = dt.datetime.combine(monday+dt.timedelta(days=7), dt.time.min, zone).timestamp()
            with self.assertRaises(ValueError):
                health.weekly(5, source(row(monday)), now-1)
            doc = health.weekly(5, source(row(monday)), now)
            self.assertEqual(now-doc['observed'], hours*3600)

    def test_cache(self):
        with tempfile.TemporaryDirectory() as temp, patch.object(pulse, 'now', return_value=self.clock):
            directory = Path(temp)
            path = directory/'flu.json'
            def refresh():
                pulse.refresh(5, directory, 'flu', pulse.paris_flu, health.POLL)
            with patch.object(pulse, 'get', side_effect=source(row(self.day))) as get:
                refresh()
                original = path.read_bytes()
                self.assertEqual(json.loads(original)['received'], self.clock)
                refresh()
                self.assertEqual(get.call_count, 1)
            os.utime(path, (0, 0))
            os.utime(directory/'.flu-attempt', (0, 0))
            with patch.object(pulse, 'get', side_effect=ConnectionError) as outage:
                refresh()
                refresh()
                self.assertEqual(outage.call_count, 1)
                self.assertEqual(path.read_bytes(), original)
            os.utime(directory/'.flu-attempt', (0, 0))
            with patch.object(pulse, 'get', side_effect=source(row(self.day-dt.timedelta(days=7)))):
                refresh()
                self.assertEqual(path.read_bytes(), original)

    @unittest.skipUnless(LIVE, 'use --live to check publishers')
    def test_live(self):
        def export(url, where):
            r = pulse.request(url+'/exports/json', where=where)
            return r.json()
        doc = health.profile(export(health.DREES, "dep='75'"),
                             export(health.ODISSE, health.ALL_AGES+" and date_complet>=date'2021-01-01' and date_complet<date'2024-01-01'"))
        self.assertEqual(doc, json.loads(health.OUTPUT.read_text()))
        with tempfile.TemporaryDirectory() as temp:
            pulse.refresh(5, Path(temp), 'flu', pulse.paris_flu, health.POLL)
            latest = json.loads((Path(temp)/'flu.json').read_text())
            print('Weekly observation', latest['rows'][0])
            self.assertGreater(latest['received'], latest['observed'])


if __name__ == '__main__':
    unittest.main()
