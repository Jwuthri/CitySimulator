"""Offline tests for transit, water data, event calendars and fail-safe refresh."""
from pathlib import Path
from unittest.mock import patch
import os
import tempfile
import unittest
import sys

sys.path.insert(0,str(Path(__file__).resolve().parent/'Maps'))
import live_pulse as pulse
from google.transit import gtfs_realtime_pb2 as rt

class PulseTest(unittest.TestCase):
    def test_missing_hours(self):
        with patch.object(pulse,'get',return_value={'hourly':{'time':[1,2,3],'pm2_5':[0,None,11],
                  'pm10':[3,5,20],'aerosol_optical_depth':[None,None,.63],'dust':[0,2,None]}}):
            rows=pulse.air(9)['rows']
            self.assertEqual([r['at'] for r in rows],[1,3])
            self.assertEqual(rows[0]['optical'],0)
        with patch.object(pulse,'now',return_value=4),patch.object(pulse,'get',return_value={
                'hourly':{'time':[1,2,3],'sea_level_height_msl':[-.64,None,0]}}):
            self.assertEqual([x['value'] for x in pulse.water(11)['rows']],[-.64,0])
    def test_sunlight_hours(self):
        hourly=dict(time=[100,200,300],cloud_cover_low=[1,None,0],cloud_cover_mid=[2,3,0],
                    cloud_cover_high=[4,5,0],direct_radiation=[150,130,0],diffuse_radiation=[12,22,0],
                    wind_gusts_10m=[27,17,0])
        with patch.object(pulse,'get',return_value=dict(hourly=hourly)) as request:
            for city in pulse.regions:
                result=pulse.sunlight(city)['rows']
                self.assertEqual([r['at'] for r in result],[100,300])
                self.assertEqual(result[0],dict(at=100,low=1,mid=2,high=4,direct=150,diffuse=12,gust=27))
                self.assertEqual(result[1]['direct'],0)
                self.assertEqual(request.call_args.kwargs['past_days'],7)
                self.assertEqual(request.call_args.kwargs['timeformat'],'unixtime')
    def test_local_calendar(self):
        with patch.dict(os.environ,{},clear=True),patch.object(pulse,'get',side_effect=ConnectionError()):
            # Map 12 (Amsterdam) has no --pulse job. Check every supported
            # calendar, including the fallback if all public feeds are down.
            self.assertEqual(set(pulse.REGULAR),set(range(5,12)))
            for i in pulse.REGULAR:
                rows=pulse.events(i)['rows']
                self.assertTrue(rows)
                self.assertTrue(all(pulse.near(i,q['lat'],q['lon']) and q['at']<q['until'] for q in rows))
                self.assertEqual(rows,sorted(rows,key=lambda x:x['at']))
    def test_atomic_refresh(self):
        with tempfile.TemporaryDirectory() as temp:
            folder=Path(temp)
            pulse.refresh(7,folder,'level',lambda i:dict(rows=[dict(at=1,value=0)]),0)
            path=folder/'level.json'
            before=path.read_bytes()
            pulse.refresh(7,folder,'level',lambda i:dict(rows=[]),0)
            self.assertEqual(before,path.read_bytes())
            pulse.refresh(7,folder,'level',lambda i:dict(rows=[dict(value=float('nan'))]),0)
            self.assertEqual(before,path.read_bytes())
            self.assertEqual(set(folder.iterdir()),{path})
    def test_paris_trip_date_and_cancellation(self):
        entity=rt.FeedEntity(id='fixture')
        u=entity.trip_update
        u.trip.trip_id='OCESN6180F123'
        u.trip.start_date='20261114'
        call=u.stop_time_update.add()
        call.stop_id='StopPoint:OCETGV INOUI-87686006'
        call.arrival.time=pulse.now()+120
        call.arrival.delay=240
        with patch.dict(os.environ,{},clear=True),patch.object(pulse,'gtfs',return_value=[entity]):
            update=pulse.service(5)
            self.assertEqual(update['adjust'][0]['train'],6180)
            self.assertEqual(update['adjust'][0]['day'],20261114)
            self.assertEqual(update['adjust'][0]['delay'],240)
            u.trip.schedule_relationship=3
            self.assertTrue(pulse.service(5)['adjust'][0]['cancel'])
    def test_toei_stations(self):
        for a,b in pulse.toei_stations().values():self.assertTrue(pulse.near(9,a,b))
        self.assertGreater(len(pulse.toei_stations()),30)
    def test_no_dubai_reports_without_feed(self):
        with patch.dict(os.environ,{},clear=True):
            self.assertIsNone(pulse.service(11))

if __name__=='__main__':
    unittest.main()
