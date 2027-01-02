"""Frozen local-only inputs for the four-way Beaux-Arts comparison."""
import json
import cv2
import numpy as np
from functools import lru_cache
from draw import C,D,save,digest
from hybrid_bench import CITY,H
from project import project,basis,pinhole

sites=json.loads((D/'sites.json').read_text())
cal=json.loads((D/'calibration.json').read_text())
hashes=json.loads((D/'sources.json').read_text())
cameras={s['source']['id']:s for s in sites}

@lru_cache(3)
def load(sid):
    path=C/(sid+'.jpg')
    if digest(path)!=hashes[sid]:
        raise ValueError(path)
    return cv2.imread(str(path),cv2.IMREAD_COLOR|cv2.IMREAD_IGNORE_ORIENTATION)

def image(sid,xyz):
    s=cameras[sid]
    return project(load(sid),np.array(cal[s['key']]['matrix']),xyz-np.r_[s['source']['gps'],2.5])

def prepare():
    keys={s['key']:f"p5-{s['seed']}-{s['edge']}" for s in sites}
    records={r['key']:r for l in (CITY/'ParisStreetVision.jsonl').open() if (r:=json.loads(l))['key'] in keys.values()}
    assert len(records)==len(keys)==16
    checks=json.loads((D/'checks.json').read_text())['views']
    poses=json.loads((D/'poses.json').read_text())
    for p in poses:
        name='photo-'+p['key']+'.jpg'
        assert digest(D/name)==checks[p['key']]['hashes'][name]
        p['photo']='../'+name
    for s in sites:
        k=s['key']
        s['wall']=records[keys[k]]
        mid=(np.array(s['left'])+s['right'])/2
        def distance(i):
            return np.linalg.norm(mid-cameras[i]['source']['gps'])
        others=sorted((i for i in cameras if i!=s['source']['id']),key=distance)
        # Each wall reserves a separate, oblique view. The same panorama may
        # supply a different wall. The split is per wall, not per street.
        sid=others.pop(1 if distance(others[1])<14 else 0)
        s['held']=sid
        s['alternates']=[i for i in others[:3] if distance(i)<24]
        eye=np.r_[cameras[sid]['source']['gps'],2.5]
        aim=np.r_[mid,min(6,s['wall']['eave']*.37)]
        fov=84.
        xyz=eye+pinhole(1440,960,fov)@basis(aim-eye)
        name=f'photo-{k}-held.jpg'
        assert cv2.imwrite(str(H/name),image(sid,xyz),[cv2.IMWRITE_JPEG_QUALITY,96])
        poses.append(dict(key=k+'-held',site=k,eye=eye,aim=aim,fov=fov,panorama=sid,photo=name))
    poses.extend([dict(p,key=p['site']+'-night') for p in poses if p['key'].endswith('-street')])
    save(H/'sites.json',sites)
    save(H/'poses.json',poses)

if __name__=='__main__':
    prepare()
