"""Replay new camera poses offline and verify strip and origin hashes while the survey runs."""
import argparse
import collections
import datetime
import hashlib
from pathlib import Path
import time

import cv2

from paris_luna import B, F, END, jsonlines
from paris_photo_match import inventories, compact
from paris_photo_replay import reproduce
from paris_photos import fetch
from draw import digest


def replay(sites, sources, follow):
    offsets={folder:0 for folder in sources}
    passed={}
    seen=set()
    for folder in sources:
        file=folder/'camera-checks.jsonl'
        succeeded=passed[folder]={}
        if file.exists():
            for r in jsonlines(file):
                if r['key'] in succeeded:raise ValueError('Duplicate replay entry '+r['key'])
                succeeded[r['key']]=r
    cv2.setNumThreads(1)
    while time.time()<END:
        counts=collections.Counter()
        for folder in sources:
            path=folder/'photos.jsonl'
            if not path.exists():continue
            last=None
            with path.open() as stream,(folder/'camera-checks.jsonl').open('a') as proof:
                stream.seek(offsets[folder])
                while True:
                    raw=stream.readline()
                    if not raw.endswith('\n'):break
                    offsets[folder]=stream.tell()
                    import json
                    r=json.loads(raw)
                    if r.get('status')!='ok':continue
                    key=r['key']
                    src=r['source']
                    if (key,r['sha256']) in seen:raise ValueError('Repeated crop '+key)
                    seen.add((key,r['sha256']))
                    check=dict(key=key,sha256=r['sha256'],sid=r['sid'],original=src['sha256'],
                               manifest=hashlib.sha256(raw.encode()).hexdigest())
                    if key in passed[folder]:
                        if passed[folder][key]!=check:raise ValueError('Changed result '+key)
                        continue
                    if last!=src['id']:
                        original=src.copy()
                        im=fetch(original,None)
                        last=src['id']
                    if src['sha256']!=original['sha256'] or r['sid']!=last:
                        raise ValueError('Invalid source '+key)
                    if digest(folder/'walls'/(key+'.jpg'))!=r['sha256']:
                        raise ValueError('Invalid strip '+key)
                    reproduce(r,sites[key],im)
                    print(compact(check),file=proof)
                    passed[folder][key]=check
                    counts[folder.name]+=1
                    if counts[folder.name]%500==0:
                        proof.flush()
                        print(folder.name,len(passed[folder]))
        print(datetime.datetime.now().isoformat(timespec='seconds'),{d.name:len(v) for d,v in passed.items()})
        if not follow or all((d/'luna/photos-finished').exists() for d in sources):
            if follow and counts:continue
            break
        time.sleep(55)


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('folders',nargs='+',type=Path)
    p.add_argument('--follow',action='store_true')
    args=p.parse_args()
    replay({s['key']:s for s in inventories(True)},args.folders,args.follow)
