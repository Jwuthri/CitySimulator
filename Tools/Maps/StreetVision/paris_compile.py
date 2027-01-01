"""Compile the measured wall strips and immutable Codex observations into Tidehaven facades."""
import argparse
from collections import Counter, defaultdict
import json
from multiprocessing import get_context
from pathlib import Path
import re
import time

import cv2
import numpy as np

from draw import ROOT, digest
from emit import parameters
from paris_index import build_index
from paris_luna import original, B, F, L, jsonlines
from relief import fit

cv2.setNumThreads(1)
WALL = dict(L='pale limestone',W='white plaster',C='cream render',S='sandstone',
            R='red brick',B='brown brick',G='gray stone',P='pink render')
ROOF = dict(M='mansard',Z='zinc',S='slate',T='terracotta',F='flat')
DORMER = dict(N='none',R='rectangular',A='arched')
TRIM = dict(K='black',G='green',B='blue',R='red',N='brown',C='cream',W='white',Y='gray')
SHUTTER = dict(N='none',I='ivory',S='sage',G='gray',D='dark',B='brown')
RAIL = dict(N='none',G='guards',B='projecting',C='continuous')
SHAPE = dict(T='tall',N='standard',S='short',A='arched')
HEAD = dict(P='plain',L='ledge',K='keystone',D='pediment')
OPEN = dict(D='door',G='gate',A='archway',S='display',H='shutter',W='window')
ORNAMENT = dict(P='minimal',M='moulded',O='ornate')
JOINTS = dict(N='smooth',B='base',A='all')
PACKAGE = 'ParisStreetVision.jsonl'


def decode(src):
    if not src:
        raise ValueError('no_line')
    line = src.upper().strip().strip('.').replace('–','-').replace('—','-')
    if line == 'X':
        raise ValueError('obscured')
    # Count letters independently of accidental whitespace within a style code.
    m = re.fullmatch(r'([A-Z ]+?)\s+([0-9][@0-9A-Z/, ]*?)\s+([A-Z].*)',line)
    if not m:
        raise ValueError('format')
    style, floors, street = [q.replace(' ','') for q in m.groups()]
    if len(style) not in (4,5) or style[0] not in WALL or style[1] not in ROOF:
        raise ValueError('style')
    wall, roof = WALL[style[0]], ROOF[style[1]]
    dormers = DORMER.get(style[2],'none')
    ornament = ORNAMENT.get(style[3],'moulded')
    joints = JOINTS.get(style[4:],'base')
    rows = []
    for part in floors.split('/'):
        match = re.fullmatch(r'(\d{1,2})([A-Z])([A-Z])([A-Z])([A-Z])(?:@([\d,]+))?',part)
        if not match:
            raise ValueError('floor_code')
        count, rail, shutters, shape, head, raw = match.groups()
        n = int(count)
        if not 1<=n<=14:
            raise ValueError('bays')
        xs = [int(q) for q in raw.split(',')] if raw else [(i+.5)*100/n for i in range(n)]
        if len(xs)!=n or xs!=sorted(set(xs)) or min(xs)<0 or max(xs)>100:
            raise ValueError('centres')
        rows.append(dict(centres=xs,shape=SHAPE[shape],rail=RAIL[rail],shutters=SHUTTER[shutters],
                         crown=HEAD[head],balcony_left=2,balcony_right=98))
    if not 1<=len(rows)<=8:
        raise ValueError('storeys')
    openings = []
    for op in street.split('/'):
        match = re.fullmatch(r'([A-Z])([A-Z])([A-Z]?)(\d{1,3})-(\d{1,3})',op)
        if not match:
            raise ValueError('street_code')
        kind, trim, awning, left, right = match.groups()
        if not 0<=int(left)<int(right)<=100:
            raise ValueError('opening_span')
        openings.append(dict(left=int(left),right=int(right),kind=OPEN[kind],trim=TRIM[trim],
                             arch=kind=='A',canopy=TRIM[awning] if awning else 'none'))
    if not 1<=len(openings)<=14:
        raise ValueError('openings')
    bays = Counter(len(r['centres']) for r in rows).most_common(1)[0][0]
    doors = [op for op in openings if op['kind'] in ('door','gate','archway')]
    shops = [op for op in openings if op['kind'] in ('display','shutter')]
    balcony = next((i+1 for i,r in enumerate(rows) if r['rail']=='continuous'),0)
    model = dict(upper_floors=len(rows),bays=bays,wall=wall,roof=roof,dormers=dormers,
                 masonry='brick' if 'brick' in wall else ('smooth' if joints=='smooth' else 'block'),
                 frames='white',ornament=ornament,ground='shops' if shops else 'residential',
                 shutters=rows[0]['shutters'],window_shape=rows[0]['shape'],door_bay=0,
                 door_color=doors[0]['trim'] if doors else 'brown',arched_ground=any(o['arch'] for o in openings),
                 shop_trim=shops[0]['trim'] if shops else 'black',awning=shops[0]['canopy'] if shops else 'none',
                 top_balcony=rows[-1]['rail']=='continuous',long_balcony_floor=balcony,
                 railings='continuous' if balcony else 'individual',occlusion='unknown')
    plan = dict(floors=rows,street=openings,joints=joints,pilasters=ornament=='ornate',
                cornice={'minimal':'plain','moulded':'moulded','ornate':'dentils'}[ornament])
    return model, plan


def color(a):
    r,g,b = np.clip(a,0,255).astype(int)
    return int((r<<16)+(g<<8)+b)


def fittings(out, image):
    # Extract blind coverage, paint and planting as compact material parameters.
    # Coordinates follow the 3% extra wall width and the original 25 m photo strip.
    h,w = image.shape[:2]
    width = out['width']
    ref = image[::-1,:,::-1].astype('f')
    def patch(x0,x1,lo,hi):
        a,b=[int(np.clip((x+.015)*w/1.03,0,w)) for x in (x0,x1)]
        j,k=[int(np.clip((y-.08)*h/24.92,0,h)) for y in (lo,hi)]
        return ref[j:k,a:b].reshape(-1,3)
    exposure = max(90,np.percentile(ref[round(h*.16):round(h*.55):4,::4].mean(2),75))
    for row in out['rows']:
        row.update(blinds=[],cloth=[],pots=[])
        pitch=row['top']-row['bottom']
        low=row['bottom']+pitch*.17
        for x,span in zip(row['x'],row['w'],strict=True):
            a,b=x-.41*span/width,x+.41*span/width
            pixels=patch(a,b,low,row['top']-.42)
            tone=np.median(pixels,axis=0) if len(pixels) else np.array([115,110,100])
            drop=np.clip((tone.mean()/exposure-.84)*1.75,0,.86)
            row['blinds'].append(round(float(drop),3))
            row['cloth'].append(color(np.clip(tone*1.24+36,76,234)))
            leaves=patch(a,b,low-.18,low+.5)
            green=(leaves[:,1]>leaves[:,0]*1.07)&(leaves[:,1]>leaves[:,2]*1.17)
            row['pots'].append(bool(len(green) and green.mean()>.09))
    for op in out['openings']:
        # Irreversible low-frequency colour statistics for the inside of a shop.
        # Avoid street-level pixels behind parked cars or pedestrians.
        if op['kind']=='display':
            op['glaze']=[]
            for band in (.48,.72):
                for j in range(4):
                    x=op['left']+(op['right']-op['left'])*(j+.5)/4
                    margin=(op['right']-op['left'])/10
                    lo=max(1.54,out['ground']*band)
                    pixels=patch(x-margin,x+margin,lo,lo+.41)
                    tone=np.median(pixels,axis=0) if len(pixels) else np.array([79,79,76])
                    op['glaze'].append(color(np.clip(tone*158/exposure+26,44,188)))
        area=patch(op['left'],op['right'],out['ground']-.48,out['ground']-.18)
        if not len(area):
            continue
        rgb=np.median(area,axis=0)
        if op['trim'] in ('red','green','blue') and rgb.argmax()==['red','green','blue'].index(op['trim']):
            op['enamel']=color(rgb*1.25)


def compile_site(site, prediction):
    model,plan=decode(prediction['line'])
    k=site['key']
    path=site.get('path',B/'walls'/(k+'.jpg'))
    if digest(path)!=prediction['sha256']:
        raise RuntimeError('Stale input '+k)
    image=cv2.imread(str(path))
    if image is None or min(image.shape[:2])<48:
        raise ValueError('image')
    width=site['width']
    if width>50 or (site['h']>35 and not site.get('lower_only')):
        raise ValueError('outside_survey_envelope')
    if width/max(len(r['centres']) for r in plan['floors']) < 1.05:
        raise ValueError('crowded_bays')
    # A visibly truncated strip must not create a run of blank corner wall.
    # Retain true asymmetric rhythms if either a floor or the street spans the gap.
    centres=[x for row in plan['floors'] for x in row['centres']]
    if width>9 and ((min(centres)>39 and min(o['left'] for o in plan['street'])>34) or
                    (max(centres)<61 and max(o['right'] for o in plan['street'])<66)):
        raise ValueError('partial_corner')
    if width/len(plan['street'])<.76:
        raise ValueError('crowded_doors')
    info=parameters(site,model,cv2.cvtColor(image,cv2.COLOR_BGR2GRAY))
    address=next((a['text'] for a in site['addresses'] if a['match']=='inside'),'')
    places=list(dict.fromkeys(a['text'] for a in site['places'] if a['match']=='inside'))
    control=dict(seed=site['seed'],vertices=site['n'],startX=site['start'][0],startZ=site['start'][1],
                 edge=site['edge'],width=width,eave=info['eave'],key=k,
                 address=address,places=places,centres=info['centres'],groundUse=model.pop('ground'),**model)
    model['ground']=control['groundUse']
    result=fit(dict(**site,model=model),control,plan,image=image)
    for row in result['rows']:
        if min(row['w'])<.35 or row['top']-row['bottom']<1.95:
            raise ValueError('invalid_window_geometry')
    if any((o['right']-o['left'])*width<.44 for o in result['openings']):
        raise ValueError('invalid_door_geometry')
    if result['ground']<2.4 or result['eave']>34:
        raise ValueError('invalid_storey_geometry')
    fittings(result,image)
    for row in result['rows']:
        for key in ['x','w']:
            row[key]=np.round(row[key],5).tolist()
        for key in ['bottom','top']:
            row[key]=round(float(row[key]),5)
    result['centres']=[round(v,5) for v in result['centres']]
    for op in result['openings']:
        for key in ['left','right']:
            op[key]=round(float(op[key]),5)
    return result


def inventory():
    for s in original():
        yield dict(s,arr=6,source_map='5.city',building='original-'+str(s['seed']),piece=0)
    for name in ['inventory_paris.jsonl','inventory_world.jsonl']:
        if (B/name).exists():
            yield from jsonlines(B/name)


def compile_candidate(pair):
    site,prediction=pair
    k=site['key']
    ar=site['arr']
    ident=(site['source_map'],site['building'],site['piece'])
    try:
        cached=site.get('prior_fit')
        if cached is not None:
            if digest(site.get('path',B/'walls'/(k+'.jpg')))!=prediction['sha256']:
                raise ValueError('Changed input '+k)
            r=json.loads(cached)
        else:
            r=compile_site(site,prediction)
        wall=(r['seed'],r['vertices'],round(r['startX'],2),round(r['startZ'],2),r['edge'])
        payload=cached or json.dumps(r,separators=(',',':'),ensure_ascii=False,allow_nan=False)
        return k,ar,ident,wall,payload,bool(r['address']),bool(r['places'])
    except (ValueError,KeyError,IndexError,cv2.error) as ex:
        return k,ar,ident,None,str(ex)[:90],False,False


def matching_fits(reuse,predictions):
    """Reuse validated raw fits within the same survey, before height and shop joins."""
    if not reuse:return {}
    folder,inputs=reuse
    direct=folder/'direct'
    meta=json.loads((direct/'coverage.json').read_text())
    if (not json.loads((folder/'validation.json').read_text())['ok']
        or digest(direct/PACKAGE)!=meta['sha256'][PACKAGE]):
        raise ValueError('Unverified fit cache')
    for name in ('inventory_paris.jsonl','inventory_world.jsonl'):
        if not (B/name).samefile(inputs/name) or (B/name).stat().st_mtime>(direct/PACKAGE).stat().st_mtime:
            raise ValueError('Changed inventory '+name)
    prev={r['key']:r for r in jsonlines(inputs/'luna/predictions.jsonl')}
    matches={}
    with (direct/PACKAGE).open() as stream:
        for line in stream:
            key=json.loads(line)['key']
            if key in prev and prev[key]==predictions.get(key):
                matches[key]=line.rstrip('\n')
    print(len(matches),'identical predictions matched to validated fits',flush=True)
    return matches


def compile_all(dest, until=None, workers=1, reuse=None):
    begin=time.time()
    predictions={r['key']:r for r in jsonlines(L/'predictions.jsonl')}
    cached=matching_fits(reuse,predictions)
    lower=set()
    if (B/'photos.jsonl').exists():
        lower={v['key'] for v in jsonlines(B/'photos.jsonl') if v.get('extent')=='lower'}
    stats=defaultdict(Counter)
    buildings=defaultdict(set)
    accepted=defaultdict(set)
    dest.mkdir(parents=True,exist_ok=True)
    target=dest/PACKAGE
    tmp=target.with_suffix('.tmp')
    seen=set()
    inputs=[]
    for s in inventory():
        ar=s['arr']
        buildings[ar].add((s['source_map'],s['building'],s['piece']))
        stats[ar]['edges']+=1
        if s['key'] in predictions:
            if s['key'] in lower:
                s=dict(s,lower_only=True)
            if s['key'] in cached:
                s=dict(s,prior_fit=cached[s['key']])
            inputs.append((s,predictions[s['key']]))
    # Collect in inventory order regardless of which CPU finishes first.
    pool=get_context('spawn').Pool(workers) if workers>1 else None
    try:
        records=pool.imap(compile_candidate,inputs,chunksize=32) if pool else map(compile_candidate,inputs)
        with tmp.open('w') as stream, (dest/'excluded.jsonl').open('w') as excludes:
            for k,ar,building,ident,payload,address,places in records:
                stats[ar]['predictions']+=1
                if not ident or ident in seen:
                    reason=payload if not ident else 'ambiguous_identity'
                    stats[ar]['excluded']+=1
                    print(json.dumps(dict(key=k,reason=reason)),file=excludes)
                    continue
                print(payload,file=stream)
                seen.add(ident)
                stats[ar]['compiled']+=1
                stats[ar]['addresses']+=int(address)
                stats[ar]['places']+=int(places)
                accepted[ar].add(building)
                if len(seen)%1000==0:
                    print(len(seen),'compiled',round(time.time()-begin,1),'s',flush=True)
                if until and len(seen)>=until:
                    break
    finally:
        if pool:
            pool.terminate()
            pool.join()
    if not seen:
        raise RuntimeError('No valid records')
    tmp.replace(target)
    idx=build_index(target)
    for ar in stats:
        stats[ar]['parts']=len(buildings[ar])
        stats[ar]['enhanced_parts']=len(accepted[ar])
    totals=sum(stats.values(),Counter())
    totals['parts']=len(set().union(*buildings.values()))
    totals['enhanced_parts']=len(set().union(*accepted.values()))
    summary=dict(arrondissements=dict(sorted(stats.items())),totals=totals,
                 reused=len(cached),seconds=round(time.time()-begin,2),sha256={p.name:digest(p) for p in [target,idx]})
    (dest/'coverage.json').write_text(json.dumps(summary,indent=2))
    print(summary['totals'],summary['seconds'],flush=True)


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--output',type=Path,required=True)
    p.add_argument('--limit',type=int)
    p.add_argument('--reuse',nargs=2,type=Path,metavar=('VERIFIED_STAGE','SOURCE_SURVEY'),
                   help='Reuse matching raw fits from an unchanged compiler and inventory')
    p.add_argument("--workers",type=int,choices=range(1,13),default=1)
    args=p.parse_args()
    compile_all(args.output,args.limit,args.workers,args.reuse)
