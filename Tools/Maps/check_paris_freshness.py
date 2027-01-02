"""Offline Paris service contract tests. Run with the updater dependencies."""
import io
import json
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from google.transit import gtfs_realtime_pb2 as pb
import live_pulse as pulse

NOW = 1800000000
TRIPS = 'sncf-trip-updates'
ALERTS = 'sncf-service-alerts'


def message(at, trip=False, bulletin=False):
    feed = pb.FeedMessage()
    feed.header.gtfs_realtime_version = '1.0'
    if at is not None:
        feed.header.timestamp = at
    if trip:
        update = feed.entity.add(id='train').trip_update
        update.trip.trip_id = 'OCESN123A'
        update.trip.start_date = '20270115'
        stop = update.stop_time_update.add(stop_id='Paris')
        stop.arrival.time = NOW + 300
        stop.arrival.delay = 45
    if bulletin:
        alert = feed.entity.add(id='notice').alert
        alert.header_text.translation.add(language='fr', text='Paris Bercy')
    return feed.SerializeToString()


class ParisService(unittest.TestCase):
    def setUp(self):
        self.data = {TRIPS: message(NOW-10, trip=True), ALERTS: message(NOW-5, bulletin=True)}
        self.log = io.StringIO()
        for context in (patch.object(pulse, 'now', return_value=NOW),
                        patch.dict(pulse.os.environ, {'TIDEHAVEN_GTFS_RT_5': ''}),
                        patch.object(pulse, 'request', side_effect=self.fetch),
                        redirect_stdout(self.log)):
            self.enterContext(context)

    def fetch(self, url):
        key = {'sncf-gtfs-rt-trip-updates': TRIPS, 'sncf-gtfs-rt-service-alerts': ALERTS}.get(
            url.rsplit('/', 1)[-1], 'custom')
        content = self.data[key]
        if isinstance(content, Exception):
            raise content
        return SimpleNamespace(content=content)

    def test_file_clocks_and_payload(self):
        with tempfile.TemporaryDirectory() as tmp:
            pulse.refresh(5, Path(tmp), 'service', pulse.service, 0)
            doc = json.loads((Path(tmp)/'service.json').read_text())
        self.assertEqual((doc['received'], doc['observed']), (NOW, NOW-5))
        self.assertEqual([(s['id'], s['observed']) for s in doc['sources']],
                         [(TRIPS, NOW-10), (ALERTS, NOW-5)])
        self.assertFalse(doc['partial'])
        self.assertEqual(doc['failed'], [])
        self.assertEqual(doc['rows'][0]['at'], NOW+300)
        self.assertEqual(doc['adjust'][0]['delay'], 45)
        self.assertEqual(doc['alerts'], ['Paris Bercy'])

    def test_one_bad_feed(self):
        for at, error in ((None, 'missing-timestamp'), (NOW-601, 'stale'),
                          (NOW+601, 'future'), (2**64-1, 'invalid')):
            with self.subTest(at=at):
                self.data[TRIPS] = message(at, trip=True)
                doc = pulse.service(5)
                self.assertTrue(doc['partial'])
                self.assertEqual(doc['failed'], [TRIPS])
                self.assertIn('trips unavailable', doc['source'])
                self.assertEqual(doc['sources'][0]['error'], error)
                self.assertEqual(doc['observed'], NOW-5)
                self.assertEqual(doc['rows'] + doc['adjust'], [])
                self.assertEqual(doc['alerts'], ['Paris Bercy'])

    def test_valid_empty_snapshot(self):
        self.data[TRIPS] = message(NOW-600)
        self.data[ALERTS] = b'\xff'
        doc = pulse.service(5)
        self.assertEqual(doc['observed'], NOW-600)
        self.assertEqual(doc['failed'], [ALERTS])
        self.assertEqual(doc['rows'] + doc['alerts'] + doc['adjust'], [])

    def test_total_outage_does_not_retimestamp(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp)/'service.json'
            pulse.refresh(5, path.parent, 'service', pulse.service, 0)
            before = path.read_bytes(), path.stat().st_mtime_ns
            self.data.update({TRIPS: TimeoutError(), ALERTS: b''})
            pulse.refresh(5, path.parent, 'service', pulse.service, 0)
            self.assertEqual(before, (path.read_bytes(), path.stat().st_mtime_ns))
        for name in (TRIPS, ALERTS):
            self.assertIn(name, self.log.getvalue())

    def test_failed_reader_rolls_back_its_own_changes(self):
        rows, alerts, adjust = [], [], []
        def broken(entities):
            rows.append({'at': NOW})
            alerts.append('discard')
            adjust.append({'delay': 60})
            raise ValueError()
        def valid(entities):
            alerts.append('keep')
        doc = pulse.paris_service(None, broken, valid, rows, alerts, adjust)
        self.assertEqual(doc['rows'] + doc['adjust'], [])
        self.assertEqual(doc['alerts'], ['keep'])
        self.assertEqual(doc['failed'], [TRIPS])

    def test_bart_keeps_legacy_behavior(self):
        def fetch(url):
            return SimpleNamespace(content=message(None, bulletin=url.endswith('alerts.aspx')))
        pulse.request.side_effect = fetch
        pulse.os.environ['TIDEHAVEN_GTFS_RT_6'] = ''
        doc = pulse.service(6)
        self.assertFalse(doc['partial'])
        self.assertEqual(doc['alerts'], ['Paris Bercy'])
        self.assertNotIn('observed', doc)

    def test_prim_opt_in(self):
        events = pulse.paris_events
        with patch.object(events.requests, 'get') as get:
            with patch.dict(pulse.os.environ, {'TIDEHAVEN_PRIM': ''}):
                self.assertIsNone(events.idfm(5))
                get.assert_not_called()
            get.return_value.json.return_value = dict(lines=[], impactedObjects=[], disruptions=[])
            with patch.dict(pulse.os.environ, {'TIDEHAVEN_PRIM': 'test-only'}):
                self.assertEqual(events.idfm(5)['rows'], [])
            get.assert_called_once_with(events.PRIM, headers={'apikey': 'test-only'},
                                        timeout=(5, 15), allow_redirects=False)

    def test_custom_is_one_snapshot_and_private(self):
        pulse.os.environ['TIDEHAVEN_GTFS_RT_5'] = 'https://example.invalid/?token=SECRET'
        self.data.update({TRIPS: TimeoutError(), ALERTS: b'', 'custom': message(NOW-3, True, True)})
        doc = pulse.service(5)
        self.assertEqual(pulse.request.call_count, 3)
        self.assertEqual(doc['failed'], [TRIPS, ALERTS])
        self.assertEqual(doc['source'], 'GTFS-RT · SNCF unavailable')
        self.assertEqual((len(doc['rows']), len(doc['alerts'])), (1, 1))
        self.data.update({TRIPS: message(NOW), 'custom': ValueError('SECRET')})
        doc = pulse.service(5)
        self.assertEqual(doc['failed'], [ALERTS, 'custom'])
        self.assertNotIn('SECRET', self.log.getvalue() + json.dumps(doc))


if __name__ == '__main__':
    unittest.main()
