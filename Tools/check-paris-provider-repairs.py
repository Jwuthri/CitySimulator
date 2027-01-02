"""Offline regression checks for Paris provider outages and recoveries."""
import datetime as dt
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import Mock, patch

sys.path.insert(0, str(Path(__file__).resolve().parent / 'Maps'))
import live_layers
import overture_catalog as catalog
import paris_utilities as utilities
import storm_rain as rain
import update_boats as boats


class Providers(unittest.TestCase):
    def test_overture_pagination(self):
        def listing(edition, more):
            marker = ('<IsTruncated>true</IsTruncated><NextContinuationToken>more</NextContinuationToken>'
                      if more else '<IsTruncated>false</IsTruncated>')
            return Mock(content=f'<List xmlns="urn:s3"><CommonPrefixes><Prefix>release/{edition}/</Prefix>'
                                f'</CommonPrefixes>{marker}</List>')
        pages = [listing('2026-12-16.2', True), listing('2026-12-16.10', False)]
        with patch.object(catalog.requests, 'get', side_effect=pages) as get:
            self.assertEqual(catalog.latest(), '2026-12-16.10')
            self.assertEqual(get.call_args.kwargs['params']['continuation-token'], 'more')
        with patch.object(catalog.requests, 'get', return_value=listing('2026-12-16.10', True)):
            with self.assertRaises(ValueError):
                catalog.latest()

    def test_archive_rotation(self):
        def archive(name):
            return f'<Contents><Key>{rain.PREFIX}{name}.csv.gz</Key></Contents>'
        files = archive('previous-2026-2027') + archive('latest-2028-2029')
        self.assertTrue(rain.rain_archive('<List>'+files+'</List>', 2026).endswith('previous-2026-2027.csv.gz'))
        with self.assertRaises(ValueError):
            rain.rain_archive('<List>'+files+'</List>', 2023)
        with self.assertRaises(ValueError):
            rain.rain_archive('<List>'+files+archive('latest-2025-2026')+'</List>', 2026)

    def test_bad_download_preserves_rain(self):
        with tempfile.TemporaryDirectory() as tmp, patch.object(rain, 'root', Path(tmp)):
            file = rain.root / 'recent.gz'
            file.write_bytes(b'prior')
            with patch.object(rain.requests, 'get', return_value=Mock(content=b'bad')), \
                    patch.object(rain, 'rain_archive', return_value=rain.METEO):
                with self.assertRaises(OSError):
                    rain.paris(refresh=True)
            self.assertEqual(file.read_bytes(), b'prior')
            self.assertFalse(file.with_suffix('.part').exists())

    def test_enedis_publish_only_complete_exports(self):
        with tempfile.TemporaryDirectory() as tmp, patch.object(utilities, 'cache', Path(tmp)):
            with patch.object(utilities, 'check_sources', return_value=['hta75']):
                with self.assertRaises(SystemExit):
                    utilities.refresh_enedis()
            self.assertEqual(utilities.source_folder(), Path(tmp))

            def page(url, target, params):
                point = [2.3,48.8]
                geom = (dict(type='Point',coordinates=point) if target.name.startswith('posts75')
                        else dict(type='LineString',coordinates=[point,[2.4,48.9]]))
                row = dict(code_iris='750010101', geometry=json.dumps(geom), code_grand_secteur='RESIDENTIEL',
                           adresse='Paris',nombre_de_logements=2,conso_totale_mwh=10,nombre_d_habitants=12)
                row[utilities.mwh] = 5
                data = dict(results=[row])
                if params:
                    data.update(total=2, next=url+'?after=1')
                target.write_text(json.dumps(data))

            with patch.object(utilities, 'check_sources', return_value=[]):
                with patch.object(utilities, 'fetch', side_effect=page):
                    utilities.refresh_enedis()
                published = utilities.source_folder()
                self.assertNotEqual(published, Path(tmp))
                self.assertEqual(len(list(utilities.enedis('bt75', offline=True))), 2)
                with patch.object(utilities, 'fetch', side_effect=ValueError('truncated')):
                    with self.assertRaises(ValueError):
                        utilities.refresh_enedis()
                self.assertEqual(utilities.source_folder(), published)
                def corrupt(url, target, params):
                    target.write_text(json.dumps(dict(total=1, results=[{}])))
                with patch.object(utilities, 'fetch', side_effect=corrupt):
                    with self.assertRaises(KeyError):
                        utilities.refresh_enedis()
                self.assertEqual(utilities.source_folder(), published)

    def test_boat_status(self):
        today = dt.date(2027, 1, 2)
        row = dict(line=2, date=str(today), times=[600, 630])
        with patch.object(boats, 'fetch'), patch.object(boats, 'shuttle', return_value={today:[600]}), \
                patch.object(boats, 'mouches', return_value={today:[600]}), patch.object(boats, 'parisiens', return_value={}):
            data = boats.refresh(today, [row])
            self.assertIn(row, data['days'])
            self.assertIn('cached', boats.summary(data, today))
            self.assertIn('winter table', boats.summary(boats.refresh(today, []), today))
            self.assertIn('estimate', boats.summary(data, dt.date(2027, 3, 26)))

    def test_recovery_targets_only_verified_layers(self):
        record = json.loads(Path(live_layers.__file__).with_name('ParisLayerProbes.json').read_bytes())
        rows = json.loads(live_layers.OUT.read_bytes())['layers']
        tagged = {(r['host'], r['id']):r for r in rows if r.get('rechecked')}
        self.assertEqual(set(tagged), {(record['host'], key) for key in record['counts']})
        for (_, key), row in tagged.items():
            self.assertEqual(row['rechecked'], record['checked'])
            self.assertTrue(row['point'] and row['keys'])
            self.assertEqual(row['nearby'], record['counts'][key] > 0)
        with tempfile.TemporaryDirectory() as tmp, patch.object(live_layers, 'CACHE', Path(tmp)):
            (Path(tmp)/(record['host']+'.checks')).write_text('{}')
            self.assertEqual(live_layers.samples_for(record['host']), {})


if __name__ == '__main__':
    unittest.main()
