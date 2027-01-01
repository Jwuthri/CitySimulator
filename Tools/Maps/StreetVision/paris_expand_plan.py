"""Additional calibrated pinhole observations, including second-choice cameras.

Rank from wall geometry and IGN eaves; verify the actual calibrated pixel mask
separately. A possible partial elevation does not count as a full measurement.
"""
import collections
import json
import math
import time

import numpy as np
import pyarrow.parquet as pq
import shapely as shp
from scipy.spatial import cKDTree
from paris_luna import B,F,jsonlines
from paris_photo_match import gps, inventories, compact
from paris_photo_planar import ANGLE,CAM_HEIGHT,FOCAL,PITCH
from paris_inventory import load_obstacles

E=B/'evening'


def missing():
    height={r['key']:r.get('eave') for r in jsonlines(B/'attributes.jsonl')}
    decision={r['key']:r['basis'] for r in jsonlines(F/'release'/'ParisStreetVision.jsonl')}
    seen=collections.defaultdict(set)
    for row in jsonlines(B/'photos.jsonl'):
        for sid in [row.get('primary_sid'),row['sid']]+[q[0] for q in row.get('alternate_attempts',[])]:
            if sid:
                seen[row['key']].add(sid)
    out=[]
    for r in inventories(True):
        k=r['key']
        if decision.get(k)!='inferred' or r['width']>50 or r['h']>35:
            continue
        h=height.get(k)
        if h and h<5.35:
            continue
        fallback=22 if r['h']<=5 else r['h']
        r.update(estimate=max(6,min(25,h or fallback)),survey_height=bool(h),first=k not in seen)
        out.append(r)
    print('eligible',len(out),flush=True)
    return out, seen


def candidates(sites,meta,seen):
    positions=gps(meta)
    ids=meta['id'].to_pylist()
    used={p.stem for p in (B/'rect').glob('*.jpg')}
    cached=np.array([k in used for k in ids])
    year=meta['date'].to_numpy().astype('datetime64[Y]').astype(int)+1970
    month=meta['date'].to_numpy().astype('datetime64[M]').astype(int)%12+1
    bearing=np.deg2rad(meta['az'].to_numpy())
    forward=np.stack([np.sin(bearing),np.cos(bearing)],axis=1)
    tree=cKDTree(positions)
    result=[]
    for start in range(0,len(sites),1200):
        sample=sites[start:start+1200]
        a,b,normal=[np.array([s[k] for s in sample]) for k in ('left','right','normal')]
        h=np.array([s['estimate'] for s in sample])
        width=np.linalg.norm(b-a,axis=1)
        mid=(a+b)/2
        near=tree.query_ball_point(mid,82.,return_sorted=True)
        i=np.repeat(np.arange(len(mid)),list(map(len,near)))
        if not len(i):continue
        j=np.concatenate(near).astype(int)
        gap=mid[i]-positions[j]
        back=-np.sum(gap*normal[i],axis=1)
        incidence=back/np.maximum(.1,np.linalg.norm(gap,axis=1))
        center=np.sum(gap*forward[j],axis=1)
        use=(incidence>.158)&(back>3.3)&(center>7.)
        i,j,incidence=[v[use] for v in (i,j,incidence)]
        if not len(i):continue
        left,right=a[i]-positions[j],b[i]-positions[j]
        z1,z2=[np.sum(v*forward[j],axis=1) for v in (left,right)]
        lateral=forward[j,::-1]*[1,-1]
        x1,x2=[np.sum(v*lateral,axis=1)*FOCAL/np.maximum(z,1) for v,z in ((left,z1),(right,z2))]
        extreme=np.maximum(abs(x1),abs(x2))
        span=x2-x1
        pm=span/width[i]
        zmin=np.minimum(z1,z2)
        visible=CAM_HEIGHT+zmin*math.tan(math.atan(540/FOCAL)+math.radians(PITCH))
        full=visible>=h[i]*.88
        enough=(zmin>6.8)&(extreme<1003)&(span>=41)&(pm>=3.35)&(visible>6.1)
        valid=enough & (full | ((pm>=5.8)&(span>=64)&(incidence>.22)))
        # Refine whether upper floors are actually visible after calibration.
        cost=2.2*(1-incidence)+np.maximum(0,extreme-872)/130+np.maximum(h[i]+.8-visible,0)*.24
        cost+=14/np.maximum(pm,1)+53/np.maximum(span,1)+.09*(2025-year[j])-.42*cached[j]
        cost+=.58*((month[j]>=4)&(month[j]<=10))+1.7*(~full)
        if valid.any():
            result.append((i[valid]+start,j[valid],cost[valid],full[valid]))
    face,cam,cost,full=[np.concatenate(q) for q in zip(*result)]
    use=np.array([ids[j] not in seen.get(sites[i]['key'],()) for i,j in zip(face,cam)])
    face,cam,cost,full=[v[use] for v in (face,cam,cost,full)]
    order=np.lexsort((cam,cost,face))
    print('proposals',len(face),len(np.unique(face)),'likely full',len(np.unique(face[full])),flush=True)
    return positions,face[order],cam[order],cost[order],full[order],cached


def line_of_sight(sites,positions,face,cam,cost,full,cached,obstacles):
    walls=np.array([[s['left'],s['right']] for s in sites])
    normal=np.array([s['normal'] for s in sites])
    selected=collections.defaultdict(list)
    # Vectorised passes allow failures near side alleys without losing clear angles.
    for start in range(0,len(face),8000):
        idx=np.arange(start,min(len(face),start+8000))
        ii=face[idx]
        mid=walls[ii].mean(1)+normal[ii]*.12
        side=(walls[ii,1]-walls[ii,0])*.40
        origins=np.column_stack([mid-side,mid,mid+side]).reshape(-1,2)
        eyes=np.repeat(positions[cam[idx]],3,axis=0)
        rays=shp.linestrings(np.stack([origins,eyes],axis=1))
        hit=obstacles.query(rays,predicate='intersects')[0]
        clear=np.ones(len(rays),bool)
        clear[hit]=False
        clear=clear.reshape(-1,3)
        ok=clear.all(axis=1)
        for k in idx[ok]:
            i,j=int(face[k]),int(cam[k])
            group=selected[i]
            if len(group)>=4:continue
            if any(np.linalg.norm(positions[j]-positions[t[0]])<3.0 for t in group):continue
            group.append((j,float(cost[k]),bool(full[k]),bool(cached[j])))
    return selected


def write(sites,photos,positions,selected):
    cameras=sorted({v[0] for angles in selected.values() for v in angles})
    sources={}
    for i,r in zip(cameras,photos.take(cameras).to_pylist()):
        r.update(gps=positions[i].tolist(),height=CAM_HEIGHT,path='rect/'+r['id']+'.jpg',
                 projection='pinhole',fov=ANGLE,date=r['date'].isoformat()+'Z')
        sources[i]=r
    for n in range(4):
        groups={}
        total=collections.Counter()
        for i,angles in selected.items():
            if len(angles)<=n:continue
            j,score,full,cached=angles[n]
            s=sites[i]
            src=sources[j]
            total['full' if full else 'partial']+=1
            total['novel' if s['first'] else 'retry_view']+=1
            if cached:total['cached']+=1
            group=groups.setdefault(j,dict(source=src,sites=[]))
            group['sites'].append(dict(s,score=round(score,5),proposed_full=full,plan='expanded_pin'))
        print('rank',n,'cameras',len(groups),'sites',total,flush=True)
        with (E/f'pin{n}.jsonl').open('w') as out:
            for group in sorted(groups.values(),key=lambda g:min(t['score'] for t in g['sites'])):
                print(compact(group),file=out)


if __name__=='__main__':
    begin=time.time()
    sites,seen=missing()
    photos=pq.read_table(B/'pinhole.parquet')
    args=candidates(sites,photos,seen)
    print('selecting',time.time()-begin,flush=True)
    selected=line_of_sight(sites,*args,load_obstacles())
    write(sites,photos,args[0],selected)
    print('elapsed',time.time()-begin)
