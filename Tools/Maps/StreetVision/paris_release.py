"""Fill ordinary street elevations from surveyed local typologies and mapped envelopes.

Always keep missing observations distinct from observed records. No image downloads,
model calls or building-specific editing. Outputs are staged for QA before packaging.
"""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
import random
import time

import numpy as np
from scipy.spatial import cKDTree

from draw import digest
import paris_retail
from paris_materials import materials
from paris_compile import inventory, PACKAGE, build_index, B, jsonlines

PALETTE = {
    'pale limestone': (224,212,192), 'white plaster': (228,225,218),
    'cream render': (225,212,189), 'sandstone': (209,188,163),
    'gray stone': (180,177,169), 'pink render': (220,188,170),
    'brown brick': (160,108,81), 'red brick': (177,94,65)
}
SPECIAL = {'religious','transportation','sports','agricultural','industrial'}
PROTECTED_ROOFS = {'dome','round','pyramidal','sawtooth'}
MATERIAL = {'stone':'pale limestone','brick':'red brick','concrete':'gray stone',
            'concrete_block':'gray stone','plaster':'white plaster',
            'metal':'gray stone','glass':'gray stone','wood':'sandstone'}
def clamp(v,lo,hi):
    return max(lo,min(v,hi))


def era(a):
    p=a.get('period','')
    if not p:
        return 0
    if p in ('pre-1800','1801-1850'):
        return 1
    if p=='1851-1914':
        return 2
    if p=='1915-1939':
        return 3
    return 4 if p in ('1940-1967','1968-1975','1976-1981') else 5


def middle(s):
    return [(x+y)/2 for x,y in zip(s['left'],s['right'])]


def roofkind(a,d,observed):
    shape=a.get('roof_shape')
    if shape=='flat':
        return 'flat'
    if shape in ('mansard','gambrel'):
        return 'mansard'
    material={'slate':'slate','tiles':'terracotta','zinc':'zinc'}.get(a.get('roof_material'))
    if material:
        return material
    if shape:
        return 'zinc'
    if not observed and era(a)>=4:
        return 'flat'
    return d['roof']


def envelope(s,a,d,observed):
    """One common set of floor heights for the entire polygon, including corners."""
    roof=roofkind(a,d,observed)
    eave=a.get('eave')
    if not eave and a.get('height'):
        eave=a['height']-min(a['height']*.23,0 if roof=='flat' else 3.66 if roof=='mansard' else 2.82)
    levels=a.get('levels')
    pitch=3.24 if era(a)<4 else 2.97
    if not eave:
        if observed:
            eave=d['eave']
        elif levels:
            eave=pitch*levels+.45
        elif s['h']>5:
            eave=s['h']-(0 if roof=='flat' else 2.6)
        else:
            # The central map uses 5 m to mark missing height.
            eave=d['eave'] if a.get('usage') not in ('outbuilding','service') else 4
    if eave>54 or s['h']>65:
        return 'high_rise'
    if a.get('roof_shape') in PROTECTED_ROOFS or a.get('usage') in SPECIAL:
        return 'special_use'
    if eave<5.35 or (levels==1 and eave<7):
        # Keep ambiguous annexes and stacked map features on the previous path.
        # A ground-only parcel has no upper windows and no borrowed dormers.
        if eave<3.2 or s['h']>10 or observed or not a.get('eave') or a.get('usage') not in (
                'residential','commercial','outbuilding','service','education','civic'):
            return 'low_shell'
        eave=round(eave,3)
        return dict(roof=roof,eave=eave,ground=eave,levels=[eave])
    if not observed and a.get('usage') in ('outbuilding','service') and eave<8:
        return 'ancillary'
    n=d['upper_floors'] if observed else 0
    if not n or not 2.42<=(eave-.36)/(n+1)<=4.15:
        n=max(1,round((eave-.48)/pitch)-1)
        if levels and levels>1 and 2.47<=(eave-.36)/levels<=4.12:
            n=levels-1
    eave=round(eave,3)
    # Hold the fitted spacing when the observed number of storeys is plausible.
    ground=d['ground']*eave/d['eave'] if observed and n==len(d['rows']) else (eave-.45)/(n+1)+.45
    ground=round(clamp(ground,2.54,min(5.55,eave-2.28*n)),4)
    weights=([r['top']-r['bottom'] for r in d['rows']] if observed and n==len(d['rows'])
             else [1.05 if j==0 else .95 if j==n-1 else 1 for j in range(n)])
    levels=[round(ground+(eave-ground)*sum(weights[:i])/sum(weights),4) for i in range(n+1)]
    if min(v-u for u,v in zip(levels,levels[1:]))<2:
        levels=[round(ground+(eave-ground)*i/n,4) for i in range(n+1)]
    return dict(roof=roof,eave=eave,ground=ground,levels=levels)


def harmonize(record,env):
    n=len(env['levels'])-1
    rows=record['rows']
    result=[]
    for j,(lo,hi) in enumerate(zip(env['levels'],env['levels'][1:])):
        i=clamp(int((j+.5)*len(rows)/n),0,len(rows)-1)
        result.append(dict(rows[i],bottom=lo,top=hi))
    record.update(roof=env['roof'],eave=env['eave'],ground=env['ground'],upper_floors=n,rows=result)
    if env['roof']=='flat':
        record['dormers']='none'


def finishes(a,ref,rng):
    modern=era(a)>=4
    mat=a.get('wall_material')
    wall=MATERIAL.get(mat,ref['wall'])
    if mat=='brick' and ref['wall']=='brown brick':
        wall='brown brick'
    if modern and not mat and wall=='pale limestone':
        wall='white plaster' if rng.random()<.7 else 'gray stone'
    rgb=PALETTE[wall]
    if a.get('wall_color'):
        raw=a['wall_color'].lstrip('#')
        if len(raw)==6:
            rgb=tuple(int(raw[i:i+2],16) for i in (0,2,4))
    elif wall==ref['wall']:
        rgb=tuple(round(v*.55+w*.45) for v,w in zip(rgb,ref['tint']))
    value=rng.randint(-11,6)
    tint=[clamp(c+value+rng.randint(-2,2),35,243) for c in rgb]
    brick='brick' in wall
    joints='all' if brick else 'smooth' if modern or mat=='plaster' else ref['joints']
    return dict(tint=tint,wall=wall,joints=joints,
                masonry='brick' if brick else 'smooth' if joints=='smooth' else 'block',
                dormers='none' if modern else ref['dormers'],
                ornament='minimal' if modern else ref['ornament'],
                cornice='plain' if modern else ref['cornice'],
                pilasters=not modern and ref['pilasters'])


def inferred(s,a,d,env,finish):
    """Adapt architectural rhythms only. No neighbouring names, shops, addresses or signs."""
    w=s['width']
    rng=random.Random(s['key'])
    modern=era(a)>=4
    pitch=clamp(d['width']/d['bays'],2.28,3.7)
    n=clamp(round(w/pitch),1,32)
    bay=w/n
    # Small variations run vertically through a stack, never through the piers.
    xs=[round((j+.5+rng.uniform(-.038,.038))/n,5) for j in range(n)]
    spans=[round(min(bay*rng.uniform(.47,.56) if not modern else bay*.62,2.13),3) for _ in xs]
    rows=[]
    count=len(env['levels'])-1
    for j in range(count):
        obs=d['rows'][int((j+.5)*len(d['rows'])/count)]
        rail=obs['rail']
        if modern and rail=='guards' and a.get('usage')!='residential':
            rail='none'
        row=dict(x=xs,w=spans,shape='standard' if modern else obs['shape'],
                 shutters='none' if modern else obs['shutters'],
                 rail=rail,crown='plain' if modern else obs['crown'],left=.025,right=.975,
                 blinds=[],cloth=[],pots=[])
        for _ in xs:
            row['blinds'].append(round(rng.uniform(.19,.83),2) if rng.random()<.22 else 0)
            row['cloth'].append(rng.choice((0xc4bba7,0xd9cec2,0xede4ca,0xafbab7,0xe5d6c6)))
            row['pots'].append(rail!='none' and rng.random()<.065)
        rows.append(row)
    primary=s['rank']==1
    address=next((r['text'] for r in s['addresses'] if r['match']=='inside'),'')
    places=list(dict.fromkeys(r['text'] for r in s['places'] if r['match']=='inside'))
    utility=count==0 and a.get('usage') in ('outbuilding','service')
    shop=not utility and (bool(places) or (primary and a.get('usage')=='commercial'))
    trim=rng.choice(('gray','black','green','blue','brown')) if shop else 'brown'
    # Prefer a carriage gate on wider pre-war parcels and smaller doors elsewhere.
    door=rng.randrange(n) if primary and not (shop and n==1) else -1
    openings=[]
    for i,x in enumerate(xs):
        kind=('gate' if not modern and bay>=2.8 and rng.random()<.32 else 'door') if i==door else ('display' if shop else 'window')
        half=(.43 if kind=='display' else .39 if kind=='gate' else .28 if kind=='door' else .245)/n
        openings.append(dict(left=round(x-half,5),right=round(x+half,5),kind=kind,
                             arch=kind=='gate' and era(a) in (1,2),canopy='none',
                             trim=trim if kind!='window' else 'white'))
    if shop:
        # A retail unit often spans several bays. Keep structural entrance
        # doors separate, aggregate contiguous displays into fasciae.
        need=max(1,len(places))
        limit=max(1,min(3,(n-int(door>=0))//need))
        merged=[]
        run=0
        for op in openings:
            if op['kind']=='display' and 0<run<limit:
                merged[-1]['right']=op['right']
                run+=1
            else:
                merged.append(op)
                run=int(op['kind']=='display')
        openings=merged
    if count==0:
        finish=dict(finish,dormers='none',ornament='minimal',cornice='plain',pilasters=False)
        if utility:
            openings=[dict(left=.5-min(.41,1.46/w),right=.5+min(.41,1.46/w),
                           kind='shutter',trim='gray',arch=False,canopy='none')] if primary else []
            places=[]
    return dict(seed=s['seed'],vertices=s['n'],startX=s['start'][0],startZ=s['start'][1],
                edge=s['edge'],width=round(w,5),key=s['key'],basis='inferred',donor=d['key'],
                address=address,places=places,groundUse='shops' if shop else 'residential',
                bays=n,frames='white',shop_trim=trim,rows=rows,openings=openings,**finish)


def lower_floors(row, survey, reach):
    """Keep only whole visible floors. Leave hidden rows and the roof to the envelope."""
    count=0
    for j,(layer,actual) in enumerate(zip(row['rows'],survey['rows'])):
        if layer['top']>reach:
            break
        row['rows'][j]=dict(actual,bottom=layer['bottom'],top=layer['top'])
        count+=1
    if not count:
        return False
    row.update(basis='partial',observedRows=count,observedHeight=reach)
    for field in ('openings','groundUse','bays','frames','shop_trim','wall','masonry','tint','joints'):
        if field in survey:
            row[field]=survey[field]
    # Align unobserved floors to measured piers. Their ornament, railings and
    # shutters are still estimates, and their count comes from the envelope.
    anchor=row['rows'][count-1]
    for layer in row['rows'][count:]:
        for field in ('blinds','cloth','pots'):
            a=layer[field]
            layer[field]=[a[i%len(a)] for i in range(len(anchor['x']))]
        for field in ('x','w','left','right'):
            layer[field]=anchor[field]
    return True


def previous_fronts():
    """Return the primary wall and previous source for each accepted part."""
    root=B/'baseline'
    if not (root/'constraints.jsonl').exists():
        return {}
    names={r['main'] for r in jsonlines(root/'constraints.jsonl')}
    return {r['key']:r.get('donor') for r in jsonlines(root/PACKAGE) if r['key'] in names}


def prioritize(walls, measured, meta, previous):
    """A side view must not displace a valid measured primary or collapse a part."""
    walls.sort(key=lambda s:(s['key'] not in measured,s['rank'],-s['width']))
    primary=next((s for s in walls if s['key'] in previous),None)
    if not primary:
        return
    if previous[primary['key']] is None:
        if primary['key'] not in measured:
            raise ValueError('Lost prior photo '+primary['key'])
        choice=primary
    else:
        candidates=[s for s in walls if s['key'] in measured]
        choice=next((s for s in candidates if isinstance(
            envelope(s,meta.get(s['key'],{}),measured[s['key']],True),dict)),None)
        if not choice:
            # A view of a low annex cannot establish a new upper storey.
            # Preserve its shop survey and use the previously supported envelope.
            for s in candidates:
                del measured[s['key']]
            choice=primary
    walls.remove(choice)
    walls.insert(0,choice)


def release(direct,dest):
    if dest.resolve()==direct.resolve():
        raise ValueError('Use a separate staging folder')
    dest.mkdir(exist_ok=True,parents=True)
    start=time.monotonic()
    measured={s['key']:s for s in jsonlines(direct/PACKAGE)}
    # An incomplete wall cannot set building height or supply another wall.
    cropped={}
    if (B/'photos.jsonl').exists():
        for r in jsonlines(B/'photos.jsonl'):
            if r.get('extent')=='lower' and r['key'] in measured:
                direct_lower=measured.pop(r['key'])
                direct_lower['rows']=direct_lower['rows'][:r.get('review',{}).get('rows',8)]
                cropped[r['key']]=(direct_lower,r['observed'])
    meta={a['key']:a for a in jsonlines(B/'attributes.jsonl')}
    details=paris_retail.observations()
    if (B/'context.jsonl').exists():
        for q in jsonlines(B/'context.jsonl'):
            meta[q['key']]['usage']=q['usage']
    groups=defaultdict(list)
    samples=[]
    for s in inventory():
        k=s['key']
        groups[s['source_map'],s['building'],s['piece']].append(s)
    fronts=[]
    previous=previous_fronts()
    original_midpoints={s['key']:middle(s) for g in groups.values() for s in g if s['key'] in measured}
    for walls in groups.values():
        prioritize(walls,measured,meta,previous)
        main=walls[0]
        fronts.append(main)
        k=main['key']
        if k in measured:
            check=envelope(main,meta.get(k,{}),measured[k],True)
            if isinstance(check,dict):
                # Never borrow a rejected or preserved elevation. Avoid using
                # observations with contradictory floor counts as templates.
                for subject in walls:
                    row=measured.get(subject['key'])
                    if row and abs(len(check['levels'])-1-row['upper_floors'])<=1:
                        samples.append(subject)
    if not samples:
        raise RuntimeError('No observed elevations to calibrate from')
    tree=cKDTree([middle(s) for s in samples])
    distances,neighbors=tree.query([middle(s) for s in fronts],k=list(range(1,min(24,len(samples))+1)),workers=3)
    def relative(i,s,a):
        # Match nearby surveyed rhythm, giving construction era and street precedence.
        def score(item):
            distance,j=item
            other=samples[j]
            m=meta.get(other['key'],{})
            year=era(a)
            period=era(m)
            val=distance + (0 if s['street'] and s['street']==other['street'] else 65)
            if year and period:
                val+=abs(year-period)*36+120*((year>=4)!=(period>=4))
            if a.get('wall_material') and m.get('wall_material')!=a['wall_material']:
                val+=85
            if a.get('usage') and m.get('usage')!=a['usage']:
                val+=40
            if a.get('eave'):
                val+=abs(a['eave']-measured[other['key']]['eave'])*6
            val+=abs(min(35,s['width'])-min(35,other['width']))*2.3
            return val
        d,j=min(zip(np.atleast_1d(distances[i]),np.atleast_1d(neighbors[i])),key=score)
        return measured[samples[j]['key']],float(d)
    stats=defaultdict(Counter)
    parts=defaultdict(set)
    enhanced=defaultdict(set)
    photo_parts=defaultdict(set)
    skipped=Counter()
    distances_used=[]
    total=dest/PACKAGE
    tmp=total.with_suffix('.tmp')
    with tmp.open('w') as output, (dest/'retained.jsonl').open('w') as omit, (dest/'constraints.jsonl').open('w') as provenance:
        for i,(gid,walls) in enumerate(groups.items()):
            main=walls[0]
            k=main['key']
            a=meta.get(k,{})
            observed=k in measured
            ref,distance=(measured[k],0.) if observed else relative(i,main,a)
            env=envelope(main,a,ref,observed)
            if isinstance(env,str) and not observed and previous.get(k):
                # An inferred roof type can change clearance on very short
                # buildings. Re-evaluate with the known compatible reference.
                ref=measured[previous[k]]
                distance=float(np.linalg.norm(np.subtract(middle(main),original_midpoints[previous[k]])))
                env=envelope(main,a,ref,False)
            if k in previous and isinstance(env,str):
                raise ValueError('Lost previously supported envelope '+k+' '+env)
            shared=next((details[s['key']] for s in walls if details.get(s['key'],{}).get('skin') in ('glass','ribbon')),None)
            finish=finishes(a,ref,random.Random(k))
            if observed:
                finish={field:ref[field] for field in finish}
            for s in walls:
                ar=s['arr']
                parts[ar].add(gid)
                c=stats[ar]
                c['edges']+=1
                key=s['key']
                reason=env if isinstance(env,str) else 'large_span' if s['width']>96 else None
                if reason:
                    c['retained']+=1
                    skipped[reason]+=1
                    print(json.dumps(dict(key=key,reason=reason)),file=omit)
                    continue
                if key in measured:
                    row=dict(measured[key],basis='photo')
                    c['compiled']+=1
                    photo_parts[ar].add(gid)
                    c['floor_count_adapted']+=int(row['upper_floors']!=len(env['levels'])-1)
                else:
                    row=inferred(s,a,ref,env,finish)
                    c['inferred']+=1
                    distances_used.append(distance)
                harmonize(row,env)
                if key in cropped and lower_floors(row,*cropped[key]):
                    c['partial']+=1
                    c['inferred']-=1
                    c['observed_lower_rows']+=row['observedRows']
                paris_retail.dress(row,a,details.get(key),shared,c,s)
                materials(row,a,details.get(key),c)
                c['single_storey']+=int(not row['rows'])
                c['addresses']+=int(bool(row['address']))
                c['places']+=int(bool(row['places']))
                c['ign_eave']+=int(bool(a.get('eave')))
                enhanced[ar].add(gid)
                print(json.dumps(row,ensure_ascii=False,allow_nan=False,separators=(',',':')),file=output)
                print(json.dumps(dict(key=key,main=k,attributes=a.get('source',''),basis=row['basis'],
                                      eave_src='IGN' if a.get('eave') else a.get('height_src') or 'fit',
                                      donor_distance=round(distance,2) if key not in measured else None),
                                 separators=(',',':')),file=provenance)
            if i and i%20000==0:
                print(i,'parts in',round(time.monotonic()-start,1),'s',flush=True)
    tmp.replace(total)
    paris_retail.withhold_echoes(dest,total,groups,stats)
    idx=build_index(total)
    totals=sum(stats.values(),Counter())
    for label,group in [('parts',parts),('enhanced_parts',enhanced),('photo_parts',photo_parts)]:
        for arr in stats:
            stats[arr][label]=len(group[arr])
        totals[label]=len(set().union(*group.values()))
    totals['buildings']=len({gid[:2] for gid in groups})
    assert totals['compiled']+totals['partial']+totals['inferred']+totals['retained']==totals['edges']
    summary=dict(arrondissements=dict(sorted(stats.items())),totals=totals,retained=skipped,
                 donor_distance_metres=dict(zip(('p50','p90','p99','max'),np.round(np.percentile(distances_used,[50,90,99,100]),1))) if distances_used else {},
                 seconds=round(time.monotonic()-start,2),sha256={p.name:digest(p) for p in [total,idx]})
    (dest/'coverage.json').write_text(json.dumps(summary,indent=2))
    print(totals,skipped,summary['seconds'])


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('direct',type=Path)
    p.add_argument('dest',type=Path)
    args=p.parse_args()
    release(args.direct,args.dest)
