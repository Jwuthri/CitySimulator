"""Offline checks for installed district files, feed validation and refresh."""
import gzip,json,struct,sys,unittest,tempfile,os
from pathlib import Path
from unittest.mock import patch
sys.path.insert(0,str(Path(__file__).resolve().parent/'Maps'))
import city_survey as survey,city_profiles,live_pulse
from regions import out,regions

# CityPulse.Start skips district jobs for Amsterdam. Check its installed layers separately.
DISTRICT_CITIES = range(5, 12)

class DistrictTest(unittest.TestCase):
    def test_amsterdam(self):
        self.assertEqual(set(regions), set(DISTRICT_CITIES) | {12})
        with (out/'12.city').open('rb') as f:
            self.assertEqual(struct.unpack('<4sI', f.read(8)), (b'THA1', 12))
        with gzip.open(out/'Drainage12.bin') as f:
            magic, city, count = struct.unpack('<4sII', f.read(12))
            self.assertEqual((magic, city), (b'DRN1', 12))
            self.assertGreater(count, 0)
        places = json.loads((out/'Places12.json').read_bytes())['places']
        self.assertTrue(places)
        self.assertTrue(all(p['kind'] in range(8) and p['name'] for p in places))

    def test_time(self):
        def opened(mask,d,h):return bool(mask[(48*d+h)//8]&(1<<(h%8)))
        m=survey.schedule('Mo-Fr 09:30-13:00,14:00-18:00; We off; Sa 20:00-02:00')
        self.assertTrue(opened(m,0,19))
        self.assertFalse(opened(m,0,26))
        self.assertTrue(opened(m,0,28))
        self.assertFalse(opened(m,2,22))
        self.assertTrue(opened(m,6,3))
        self.assertFalse(opened(m,6,4))
        self.assertEqual(survey.schedule('24/7'),bytes([255])*42)
        self.assertIsNone(survey.schedule('PH 08:00-10:00'))
    def test_street_detail(self):
        for i in DISTRICT_CITIES:
            with self.subTest(city=i):
                for file,expected in [('Access',{42,43,44,45,46,49}),('Fronts',{41}),('Locale',{i+45}),('Runways',{48})]:
                    with gzip.open(out/f'{file}{i}.bin') as f:
                        self.assertEqual(f.read(4),b'ACT1')
                        self.activity(f,expected)
                raster=gzip.decompress((out/f'Climate{i}.bin').read_bytes())
                self.assertEqual((raster[:4],len(raster)),(b'ENV1',8+262144+65536))
                self.assertTrue(set(raster[8:-65536])<={0,10,20,30,40,50,60,70,80,90,95,100})
                self.assertGreater(len(set(raster[-65536:])),32)
    def test_marine(self):
        with patch.object(live_pulse,'get') as get:
            get.return_value={'hourly':dict(time=[7,8],wave_height=[1,None],wave_direction=[10,0],
                wave_period=[5,0],ocean_current_velocity=[3.6,0],ocean_current_direction=[180,0],swell_wave_height=[.4,0])}
            self.assertIsNone(live_pulse.swell(5))
            self.assertIsNone(live_pulse.swell(8))
            for city in (6,7,9,10,11):
                rows=live_pulse.swell(city)['rows']
                self.assertEqual(len(rows),1)
                self.assertEqual(rows[0]['current'],1)
    def test_installed(self):
        for i in DISTRICT_CITIES:
            with self.subTest(city=i):
                self.assertEqual(city_profiles.project(i,*regions[i][1:3]),(4088,4088))
                r=(out/f'Relief{i}.bin').read_bytes()
                self.assertEqual((r[:4],len(r)),(b'RLF1',147460))
                self.assertGreater(max(r[4:16388]),100)
                self.assertGreater(max(struct.unpack_from('<65536H',r,16388)),100)
                s=(out/f'Season{i}.bin').read_bytes()
                self.assertEqual((s[:4],len(s)),(b'SAT1',81924))
                for j in range(5):
                    self.assertGreater(len(set(s[4+16384*j:4+16384*(j+1)])),1)
                with gzip.open(out/f'Life{i}.bin') as f:
                    def n():return struct.unpack('<i',f.read(4))[0]
                    self.assertEqual(f.read(4),b'LIF4')
                    ways=n()
                    self.assertGreater(ways,500)
                    for _ in range(ways):
                        f.read(7)
                        f.read(n()*8)
                    for width in [8,11,50]:
                        rows=n()
                        self.assertGreater(rows,20)
                        f.read(rows*width)
                    for _ in range(n()):
                        f.read(20)
                        f.read(n()*8)
                        f.read(n()*4)
                    self.activity(f,{1,2,3,5,6,11,12})
                for name,expected in [('Almanac',{20,23}),('StreetLocal',[{31},{32},{33},{34,35,36,37},{38},{39},{40}][i-5])]:
                    with gzip.open(out/f'{name}{i}.bin') as f:
                        self.assertEqual(f.read(4),b'ACT1')
                        self.activity(f,expected)
                if i in city_profiles.functions:
                    raw=(out/f'Profile{i}.bin').read_bytes()
                    self.assertEqual(raw[:4],b'PRF1')
                    pos=8
                    for _ in range(struct.unpack_from('<i',raw,4)[0]):
                        size=struct.unpack_from('<i',raw,pos+20)[0]
                        self.assertEqual(size,{5:48,6:0,7:24,8:480,10:0}[i])
                        pos+=24+2*size
                    self.assertEqual(pos,len(raw))
        self.assertGreater(struct.unpack_from('<i',(out/'Chiyoda.bin').read_bytes(),4)[0],5000)
    def activity(self,f,expected):
        kinds=set()
        for _ in range(struct.unpack('<i',f.read(4))[0]):
            kind,x,z,dx,dz,a,b,n=struct.unpack('<BffffiiH',f.read(27))
            kinds.add(kind)
            f.read(n)
            m=struct.unpack('<H',f.read(2))[0]
            if kind==33:self.assertEqual(m,168)
            if kind==52:
                self.assertGreaterEqual(a,3)
                self.assertEqual((m-2*a)%3,0)
                mesh=struct.unpack(f'<{m}H',f.read(2*m))
                self.assertLess(max(mesh[2*a:]),a)
                continue
            if kind in [1,2,49]:self.assertIn(m,(0,42))
            f.read(2*m)
        self.assertTrue(expected<=kinds,expected-kinds)
        self.assertEqual(f.read(1),b'')
    def test_carriageway(self):
        from street_extract import road_details
        flags,size=road_details({'width':'6,8 m','incline':'-5%','overtaking':'no',
            'cycleway:left':'lane','sidewalk':'none','smoothness':'intermediate','parking:right':'lane'})
        self.assertEqual(flags,sum(1<<i for i in (12,18,20,21,22)))
        self.assertEqual(size,(6.8,-5))
        self.assertEqual(road_details({'width':'8 ft','incline':'up'}),(0,(0,0)))
        self.assertEqual(road_details({'width':'100m','incline':'97%'}),(0,(0,0)))
    def test_street_encoding(self):
        import street_extract,street_sources
        i=7
        _,lat,lon,*_=regions[i]
        p=dict(lat=lat,lon=lon)
        places=dict(street=[dict(**p,tags={'highway':'crossing','button_operated':'yes',
            'tactile_paving':'yes','crossing:markings':'zebra','crossing':'traffic_signals'})],
            life=[dict(**p,tags={'amenity':'cafe','outdoor_seating':'yes','delivery':'yes','opening_hours':'24/7'})])
        ways=[dict(tags={'surface':'sett','turn:lanes':'left|through','destination':'Station','bus:lanes':'yes'})]
        rows=list(street_extract.extras(i,ways,places.__getitem__,survey.schedule))
        def head(row):return struct.unpack_from('<BffffiiH',row)
        self.assertEqual([head(r)[0] for r in rows],[11,12,1])
        self.assertEqual(head(rows[0])[5:7],(1,3+8+16+64))
        self.assertEqual(head(rows[1])[5],5+8+32+128)
        self.assertEqual(head(rows[2])[5],1+4)
        self.assertEqual(struct.unpack_from('<42H',rows[2],len(rows[2])-84),(255,)*42)
        with patch.object(street_sources,'get',side_effect=street_sources.requests.ConnectionError) as fetch:
            with self.assertRaises(street_sources.requests.ConnectionError):
                street_sources.generate(10,keep_existing=True)
            self.assertEqual(fetch.call_count,1)
    def test_almanac(self):
        import street_almanac
        for city in DISTRICT_CITIES:
            rows=[struct.unpack_from('<BffffiiH',r) for r in street_almanac.calendar(city,2026)]
            self.assertTrue(any(r[0]==20 and r[5]==20260101 for r in rows))
            if city==11:self.assertTrue(any(r[0]==21 and r[5]<=20261229<=r[6] for r in rows))
        self.assertGreater(struct.unpack_from('<i',(out/'TokyoWards.bin').read_bytes(),4)[0],50000)
    def test_activity_refresh(self):
        import street_sources,street_almanac
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            local=root/'StreetLocal7.bin'
            prior=(out/local.name).read_bytes()
            local.write_bytes(prior)
            os.utime(local,(0,0))
            with patch.object(street_sources,'generate',return_value=b'incomplete') as get:
                survey.update(7,root,out)
                survey.update(7,root,out)
                get.assert_called_once_with(7,keep_existing=True)
                self.assertEqual(local.read_bytes(),prior)
            os.utime(root/'StreetLocal.attempt',(0,0))
            with patch.object(street_sources,'generate',return_value=prior):
                survey.update(7,root,out)
                self.assertGreater(local.stat().st_mtime,1)
            old=root/'Life7.bin'
            old.write_bytes(gzip.compress(b'LIF3'))
            with patch.object(survey,'survey'),patch.object(survey,'compile_city',return_value=(out/'Life7.bin').read_bytes()):
                survey.update(7,root,out)
                self.assertEqual(gzip.decompress(old.read_bytes())[:4],b'LIF4')
    def test_refresh(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            dest=root/'Profile5.bin'
            dest.write_bytes(b'old');os.utime(dest,(0,0))
            with patch.object(city_profiles,'generate',side_effect=ValueError('offline')) as get:
                survey.update(5,root,out)
                survey.update(5,root,out)
                get.assert_called_once()
                self.assertEqual(dest.read_bytes(),b'old')
            os.utime(root/'Profile.attempt',(0,0))
            with patch.object(city_profiles,'generate',return_value=b'fresh'):
                survey.update(5,root,out)
                self.assertEqual(dest.read_bytes(),b'fresh')
    def test_publish_timetable(self):
        import live_world
        import datetime as dt
        from zoneinfo import ZoneInfo
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            today=str(dt.datetime.now(ZoneInfo('America/New_York')).date())
            old=root/'city7-prior'
            old.mkdir()
            (root/'current.txt').write_text(old.name)
            (old/'edition.json').write_text('{"date":"2025-01-01","streets":"'+today+'"}')
            for name in ['Bikes7.bin','Places7.json','Counts7.json']:(old/name).write_bytes(b'prior')
            def build(world,work,edition):
                (edition/'World7.bin').write_bytes(b'new timetable')
                return dict(date=today)
            with patch.object(live_world,'build',side_effect=build) as get:
                live_world.update(7,root,out)
                live_world.update(7,root,out)
                get.assert_called_once()
            active=root/(root/'current.txt').read_text()
            self.assertNotEqual(active,old)
            self.assertTrue(old.exists())
            self.assertEqual((active/'World7.bin').read_bytes(),b'new timetable')
            self.assertEqual((active/'Bikes7.bin').read_bytes(),b'prior')
    def test_roadstate(self):
        import datetime as dt
        with patch.object(live_pulse,'now',return_value=int(dt.datetime.fromisoformat('2026-12-10T16:00:00+01:00').timestamp())),patch.object(live_pulse,'request') as get:
            get.return_value.text='2#20261210155600#0#2\n4#20261210155700#6#1\n5#20261210145000#3#1'
            rows=live_pulse.barcelona(10)['rows']
            self.assertEqual([(r['train'],r['value']) for r in rows],[(4,6)])

if __name__=='__main__':unittest.main()
