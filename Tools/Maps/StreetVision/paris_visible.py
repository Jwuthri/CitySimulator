"""Recover real lower floors from previously truncated street photographs.

Repeat the original full-height screen with measured IGN eaves when available.
Otherwise measure only the contiguous on-sensor portion above ground. Keep the
original unfilled projection for Luna and retain the sensor height for release.
No downloads. Do not use lower-only views as shape donors for adjacent walls.
"""
import argparse
import collections
import concurrent.futures
import datetime
import hashlib
import time
from pathlib import Path

import cv2
import numpy as np

from paris_expand import setup, E
from paris_luna import B, F, END, jsonlines
from paris_photo_match import compact, inventories
from paris_photo_perspective import view, visibility
from paris_photos import fetch


def remeasure(item):
    r,s,eave=item
    source=r['source'].copy()
    im=fetch(source,None)
    if source['sha256']!=r['source']['sha256']:
        raise ValueError('Source drift '+r['key'])
    frame,mask=view(im,source,s,np.asarray(r['matrix']),source['focal'])
    height=float(np.clip(eave or (22 if s['h']<=5 else s['h']),6,25))
    stats=visibility(frame,mask,dict(s,estimate=height))
    if stats['bottom']<.96:
        return 'base_cut_off'
    full=stats['coverage']>=.93 and stats['upper']>=.77 and not r.get('lower_only')
    if not full:
        visible=np.flatnonzero(mask[::-1].mean(1)<.94)
        reach=(visible[0] if len(visible) else len(mask))*25/len(mask)
        if reach<7.5:
            return 'low'
        height=round(min(height,reach),2)
        stats=visibility(frame,mask,dict(s,estimate=height))
        if stats['coverage']<.96 or stats['upper']<.90:
            return 'narrow'
    # Check for actual detail on the visible portion, excluding extrapolated pixels.
    if stats['vegetation']>.23 or stats['wall_std']<15 or stats['vertical']<5:
        return 'unclear'
    gray=cv2.cvtColor(frame,cv2.COLOR_BGR2GRAY)
    if gray.std()<9 or np.mean(gray>246)>.79:
        return 'flat'
    stats['edge_fraction']=float((cv2.Canny(gray,45,95)>0).mean())
    if stats['edge_fraction']<.008:
        return 'featureless'
    ok,jpg=cv2.imencode('.jpg',frame,[cv2.IMWRITE_JPEG_QUALITY,94])
    if not ok:raise IOError(s['key'])
    out=dict(r,prior_reason=r['reason'],status='ok',plan='remeasured',observed=height,
             extent='full' if full else 'lower',survey_height=bool(eave),fit=dict(r['fit'],**stats),
             shape=list(frame.shape[:2]),sha256=hashlib.sha256(jpg).hexdigest())
    del out['reason']
    return out,jpg


def candidates(roots,sites,heights,closed,seen):
    groups=collections.defaultdict(list)
    for i,root in enumerate(roots):
        if not (root/'photos.jsonl').exists():continue
        for r in jsonlines(root/'photos.jsonl'):
            k=r['key']
            if k in closed or k not in sites:continue
            if r.get('reason') not in ('partial','unclear') or 'matrix' not in r:continue
            if (k,r['sid']) in seen:continue
            seen.add((k,r['sid']))
            t=r['fit']
            if t['inliers']<35 or t['median']>3.7 or t['bottom']<.96:continue
            est=heights.get(k)
            if est and est<5.35:continue
            if r['reason']=='unclear' and (not est or abs(est-r.get('estimate',sites[k]['h']))<.5):
                continue
            groups[k].append((r,sites[k],est))
    for items in groups.values():
        # Prefer the largest usable extent on a fresh pass.
        yield max(items,key=lambda item:item[0]['fit']['coverage']-item[0]['fit']['vegetation'])


def main(args):
    cv2.setNumThreads(1)
    out=setup(args.name)
    sites={s['key']:s for s in inventories(True)}
    heights={s['key']:s.get('eave') for s in jsonlines(B/'attributes.jsonl')}
    targets={s['key'] for s in jsonlines(F/'release/ParisStreetVision.jsonl') if s['basis']=='inferred'}
    closed=set(sites)-targets
    for name in args.exclude:
        closed.update(s['key'] for s in jsonlines(name/'photos.jsonl') if s['status']=='ok')
    journal=out/'photos.jsonl'
    if journal.exists():closed.update(s['key'] for s in jsonlines(journal))
    seen=set()
    stats=collections.Counter()
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool, journal.open('a') as stream:
        while time.time()<END-args.drain_seconds:
            # A producer can append its last images while we are remeasuring.
            # Take one final full read after its completion marker is visible.
            closed_at_start=all((r/'luna/photos-finished').exists() for r in args.root)
            tasks=list(candidates(args.root,sites,heights,closed,seen))
            print('evaluating',len(tasks),'visible portions')
            for item in pool.map(remeasure,tasks):
                if isinstance(item,str):
                    stats[item]+=1
                    continue
                rec,data=item
                path=out/'walls'/(rec['key']+'.jpg')
                if path.exists() and hashlib.sha256(path.read_bytes()).hexdigest()!=rec['sha256']:
                    raise ValueError('Conflicting crop '+rec['key'])
                tmp=path.with_suffix('.part')
                tmp.write_bytes(data.tobytes())
                tmp.replace(path)
                print(compact(rec),file=stream,flush=True)
                closed.add(rec['key'])
                stats[rec['extent']]+=1
            print(datetime.datetime.now().isoformat(timespec='seconds'),dict(stats))
            if not args.follow or (out/'stop').exists() or closed_at_start:break
            time.sleep(75)
    for kind in ('luna','signs','review'):
        (out/kind).mkdir(exist_ok=True)
        (out/kind/'photos-finished').touch()


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('name')
    p.add_argument('root',type=Path,nargs='+')
    p.add_argument('--exclude',action='append',default=[],type=Path)
    p.add_argument('--follow',action='store_true')
    p.add_argument('--drain-seconds',type=int,choices=(240,360,600,900),default=900,
                   help='Reserve time for the remaining Codex queue before the fixed cutoff')
    main(p.parse_args())
