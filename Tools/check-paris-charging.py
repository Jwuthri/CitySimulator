#!/usr/bin/env python3
"""Check the installed Bélib' directory offline, optionally rechecking Paris Data."""
import datetime as dt
import json
import sys
import time
import unittest

from Maps import paris_charging as ev


class Charging(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.doc = json.loads(ev.OUTPUT.read_text())
        cls.sites = cls.doc['sites']
        cls.ids = {i for s in cls.sites for i in s['ids']}

    def test_directory(self):
        self.assertEqual(self.doc['version'], 1)
        self.assertEqual(self.doc['license'], ev.LICENSE)
        self.assertEqual(len(self.sites), 410)
        self.assertEqual(len(self.ids), 2073)
        self.assertEqual(self.doc['skipped'], 46)
        self.assertEqual(len({(s['lat'], s['lon']) for s in self.sites}), len(self.sites))
        self.assertEqual(sum(len(s['ids']) for s in self.sites), len(self.ids))
        for site in self.sites:
            self.assertEqual(set(site), {'name', 'lat', 'lon', 'ids'})
            self.assertTrue(site['name'].strip() and site['ids'])
            self.assertEqual(site['ids'], sorted(site['ids']))

    def test_map(self):
        central = [s for s in self.sites if ev.inside(s)]
        self.assertEqual(len(central), 323)
        self.assertEqual(sum(len(s['ids']) for s in central), 1620)

    def test_validation(self):
        rows = [dict(id_pdc=i, adresse_station=s['name'],
                     coordonneesxy=dict(lat=s['lat'], lon=s['lon']))
                for s in reversed(self.sites) for i in s['ids']]
        self.assertEqual(ev.build(rows, len(rows), '')['sites'], self.sites)
        with self.assertRaises(ValueError):
            ev.build(rows, len(rows) + 1, '')
        for bad in [dict(id_pdc=rows[1]['id_pdc']), dict(coordonneesxy=dict(lat=2., lon=48.)),
                    dict(adresse_station='')]:
            with self.assertRaises(ValueError):
                ev.build([dict(rows[0], **bad)] + rows[1:], len(rows), '')

    @unittest.skipUnless('--live' in sys.argv, 'pass --live to probe Paris Data')
    def test_feed(self):
        rows = ev.fetch(ev.LIVE)
        self.assertEqual(len({r['id_pdc'] for r in rows}), len(rows))
        matched = [r for r in rows if r['id_pdc'] in self.ids]
        self.assertGreaterEqual(len(matched), len(self.ids) * .9)
        playable = {i for s in self.sites if ev.inside(s) for i in s['ids']}
        known = {'Disponible', 'Occupé (en charge)', 'En maintenance', 'Mise en service planifiée'}
        now = time.time()
        ages = [now - dt.datetime.fromisoformat(r['last_updated']).timestamp()
                for r in matched if r.get('last_updated') and r['id_pdc'] in playable
                and r['statut_pdc'] in known]
        self.assertTrue(ages)
        seen = sum(-60 <= a <= 1200 for a in ages)
        print(f'{len(rows)} exported, {len(matched)} matched, {seen}/{len(playable)} playable within 20 min, '
              f'newest {min(ages):.0f}s old')
        self.assertGreater(seen, 0)


if __name__ == '__main__':
    unittest.main(argv=[sys.argv[0]])
