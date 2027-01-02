"""Offline geometry checks. Run with the same local StreetVision environment."""
import unittest
import numpy as np
from hybrid_stereo import triangulate,plane,read,M,H
from hybrid_sweep import plane_map
from hybrid_features import prior

class StereoTests(unittest.TestCase):
    def test_depth_and_projection(self):
        primary=np.array([4.,2.5,4.1])
        second=np.array([-2.,2.6,5.5])
        for d in (-.25,0.,.85):
            pts=np.array([[3.,7.,d],[7.,10.,d]])
            a,b=[plane(c,pts-c) for c in (primary,second)]
            q,sep,valid=triangulate(primary,second,a,b)
            scale,offset=plane_map(primary,second,d)
            np.testing.assert_allclose(a*scale+offset,b)
            self.assertTrue(valid.all())
            np.testing.assert_allclose(pts,q,atol=1e-9)
            self.assertLess(max(sep),1e-9)
            self.assertFalse(triangulate(primary,primary,a,a)[2].any())

    def test_frozen_split(self):
        sites=read(H/'sites.json')
        self.assertEqual(len(sites),16)
        for s,r,d,f in zip(sites,read(M/'pairs.json'),read(M/'selection.json'),read(M/'fits.json'),strict=True):
            wall=s['wall']
            self.assertEqual(f['key'],wall['key'])
            self.assertEqual(s['key'],r['key'])
            self.assertEqual(s['key'],d['key'])
            self.assertEqual(s['held'],r['held'])
            self.assertNotIn(s['held'],r['source_hashes'])
            self.assertNotIn(s['held'],[t['id'] for t in r['trials']])
            accepted={t['id'] for t in r['trials'] if t['accepted']}
            self.assertEqual(accepted,set(d['validation_views']))
            for e in d['events']:
                self.assertIn(e['check'],accepted)
                if 'fit' in e:
                    self.assertIn(e['fit'],accepted)
                    self.assertNotEqual(e['fit'],e['check'])
            self.assertEqual(f['ground'],wall['ground'])
            self.assertEqual(len(f['rows']),len(wall['rows']))
            for j,row in enumerate(f['rows']):
                if not d['events']:self.assertEqual(row['bays'],prior(wall,j))
                for b in row['bays']:
                    self.assertTrue(0<=b['original']<len(wall['rows'][j]['x']))
                    self.assertTrue(0<=b['recess']<=.149)
                    self.assertTrue(row['bottom']<b['sill']<b['head']-b['arch']<=b['head']<row['top'])
if __name__=='__main__':unittest.main()
