"""A second, deterministic set of storefront views independent of the original route."""
import argparse
import hashlib
import json
import math
from pathlib import Path

import cv2
import numpy as np

from paris_qa import B, PACKAGE, inventory, jsonlines, digest, save, project, basis, pinhole


def make(folder):
    original=json.loads((folder/'poses.json').read_text())
    skip={p['source']['id'] for p in original}
    targets={}
    for s in jsonlines(folder/PACKAGE):
        if s['basis']!='photo':
            continue
        for op in s['openings']:
            w=(op['right']-op['left'])*s['width']
            if op.get('signSource') in ('detail','photo') and w>=2.5:
                slot=(w,(op['left']+op['right'])/2,s['ground'],op['inscription'])
                if s['key'] not in targets or w>targets[s['key']][0]:
                    targets[s['key']]=slot
    images={r['key']:r for r in jsonlines(B/'photos.jsonl') if r['status']=='ok' and
            r['key'] in targets and r['source'].get('projection')!='pinhole' and 'matrix' in r
            and r['source']['id'] not in skip}
    options={}
    for s in inventory():
        k=s['key']
        if k not in images:
            continue
        info=images[k]
        w,x,ground,name=targets[k]
        eye=np.array(info['source']['gps'])
        target=(1-x)*np.array(s['left'])+x*np.array(s['right'])
        d=eye-target
        distance=np.linalg.norm(d)
        if not 4.0<=distance<=18 or w/distance<.23 or np.dot(d,s['normal'])<.8*distance:
            continue
        # Select without looking at the renders or matching the transcriptions by hand.
        priority=hashlib.sha256(('Paris retail sample 1 / '+k).encode()).hexdigest()
        options.setdefault(s['arr'],[]).append((priority,s,info,target))
    if set(options)!=set(range(1,21)):
        raise ValueError(sorted(options))
    path=folder/'shops'
    path.mkdir(exist_ok=False)
    for name in (PACKAGE,'package','coverage.json','sign-conflicts.json','ParisBuildings.sqlite','finder.html'):
        if (folder/name).exists():
            (path/name).symlink_to('../'+name)
    poses=[]
    for arr,choices in sorted(options.items()):
        _,s,info,target=min(choices,key=lambda c:c[0])
        src=info['source']
        photo=B/src['path']
        if digest(photo)!=src['sha256']:
            raise ValueError(s['key'])
        im=cv2.imread(str(photo),cv2.IMREAD_COLOR|cv2.IMREAD_IGNORE_ORIENTATION)
        eye=np.r_[src['gps'],src['height']]
        along=(np.array(s['right'])-s['left'])/s['width']
        dist=np.linalg.norm(eye[:2]-target)
        w,x,ground,name=targets[s['key']]
        for style in ('front','street'):
            if style=='front':
                aim=np.r_[target,max(2.25,ground-.82)]
                fov=float(np.clip(math.degrees(2*math.atan(max(2.55,.55*w)/dist)),34,70))
            else:
                direction=1 if np.dot(eye[:2]-target,along)>0 else -1
                aim=np.r_[target+direction*along*dist*.60,eye[2]+dist*.18]
                fov=65.
            label=f'arr{arr:02}-{style}'
            view=project(im,np.array(info['matrix']),pinhole(1440,960,fov)@basis(aim-eye))
            if not cv2.imwrite(str(path/('photo-'+label+'.jpg')),view,[cv2.IMWRITE_JPEG_QUALITY,95]):
                raise IOError(label)
            poses.append(dict(key=label,site=s['key'],arr=arr,street=s['street'],point=s['location'],eye=eye,aim=aim,
                              fov=fov,source=src,source_map=s['source_map'],width=s['width'],retail=name,pool=len(choices)))
    save(path/'poses.json',poses)
    print(len(poses),'storefront views from',sum(map(len,options.values())),'eligible walls')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder',type=Path)
    make(parser.parse_args().folder.resolve())
