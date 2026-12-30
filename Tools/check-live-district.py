"""Offline checks for installed district files, feed validation and refresh."""
import gzip,struct,sys,unittest,tempfile,os
from pathlib import Path
from unittest.mock import patch
sys.path.insert(0,str(Path(__file__).resolve().parent/'Maps'))
import city_survey as survey,city_profiles,live_pulse
from regions import out,regions

class DistrictTest(unittest.TestCase):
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
    def test_installed(self):
        for i in regions:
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
                    self.assertEqual(f.read(4),b'LIF2')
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
                    self.assertEqual(f.read(1),b'')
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
