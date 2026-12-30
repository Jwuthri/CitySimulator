"""Small central extracts. Space Overpass requests and publish complete responses only."""
import gzip,json,time,requests,sys
from pathlib import Path
from city_survey import box
from regions import cache,regions
from urllib.parse import quote
filters={
    'access':(['node["entrance"]','node["door"]','node["highway"="elevator"]','node["kerb"]',
               'way["indoor"~"^(corridor|area)$"]','way["highway"="steps"]','way["highway"="footway"]["footway"="sidewalk"]',
               'way["highway"="footway"]["level"]','way["highway"="footway"]["tunnel"]',
               'way["amenity"="parking_space"]','node["amenity"="parking_space"]'],'out geom;'),
    'roof':(['way["building"]["roof:shape"]','way["building"]["roof:material"]','way["building"]["roof:direction"]',
             'nw["man_made"="chimney"]','nw["generator:source"="solar"]','nw["roof:window"]',
             'way["building:part"]["roof:shape"]','way["building"]["roof:angle"]'],'out center;')}
def fetch(i,key,folder,max_age=7):
    path=folder/f'{key}{i}.gz'
    if path.exists() and time.time()-path.stat().st_mtime<max_age*86400:return path
    q,out=filters[key]
    query='[out:json][timeout:90];('+''.join(x+box(i)+';' for x in q)+');'+out
    r=requests.get('https://overpass-api.de/api/interpreter?data='+quote(query,safe=''),timeout=145,
                   headers={'User-Agent':'Tidehaven City Simulator local research/1.0'})
    r.raise_for_status()
    data=r.json()
    if not data.get('elements') or 'remark' in data:raise ValueError(data.get('remark','Incomplete extract'))
    print(key,i,len(data['elements']),flush=True)
    temp=path.with_suffix('.part')
    temp.write_bytes(gzip.compress(r.content,3))
    temp.replace(path)
    return path
if __name__=='__main__':
    folder=cache/'CityDetail'
    folder.mkdir(parents=True,exist_ok=True)
    for i in list(map(int,sys.argv[1:])) or regions:
        for key in filters:
            try:fetch(i,key,folder,60)
            except Exception as e:print(i,key,str(e)[:130],flush=True)
            time.sleep(12)

from city_profiles import project
from street_sources import inside
from street_almanac import encode,packed
from city_survey import schedule
import re,math
def number(v,default=0):
    m=re.match(r'-?\d+(?:\.\d+)?',str(v))
    return float(m[0]) if m else default

def records(i,files):
    def load(key):
        with gzip.open(files[key]) as f:return json.load(f)['elements']
    def point(o):return project(i,o['lat'],o['lon'])
    for row in load('access'):
        t=row['tags']
        if t.get('access')=='private':continue
        if 'lat' in row:
            p=point(row)
            if not inside(p):continue
            if 'entrance' in t or 'door' in t:
                yield encode(42,p,a={'main':1,'garage':2,'service':3,'home':4,'exit':5}.get(t.get('entrance'),0),b=int(t.get('wheelchair')=='yes'),name=t.get('ref',''))
            elif t.get('highway')=='elevator':yield encode(42,p,a=6)
            elif 'kerb' in t:yield encode(42,p,a=7 if t.get('kerb') in ('lowered','flush') else 8)
            elif t.get('amenity')=='parking_space':yield encode(45,p,a=3)
            continue
        pts=[point(o) for o in row.get('geometry',[]) if o and 'lat' in o]
        if len(pts)<2:continue
        if t.get('amenity')=='parking_space':
            if pts[0]==pts[-1]:pts.pop()
            if len(pts)<2:continue
            p=tuple(sum(x)/len(pts) for x in zip(*pts))
            u,v=max(zip(pts,pts[1:]+pts[:1]),key=lambda ab:math.dist(*ab))
            if inside(p):yield encode(45,p,(p[0]+v[0]-u[0],p[1]+v[1]-u[1]),a=2 if t.get('parking_space')=='disabled' else 1)
            continue
        level=int(number(t.get('level'),-1 if 'tunnel' in t else 0))
        indoor='indoor' in t or level!=0 or 'tunnel' in t
        width=max(.8,min(9,number(t.get('width'),1.85)))
        for p,q in zip(pts,pts[1:]):
            if not inside(p) or math.dist(p,q)<.3:continue
            if indoor:yield encode(44,p,q,level,int(t.get('highway')=='steps')+2*int('conveying' in t),t.get('name',''))
            else:yield encode(43,p,q,int(width*100),int(t.get('highway')=='steps')+2*int(t.get('ramp')=='yes'))
    for row in load('roof'):
        t=row['tags']
        pos=row.get('center',row)
        if 'lat' not in pos:continue
        p=point(pos)
        if not inside(p):continue
        if t.get('generator:source')=='solar' or 'man_made' in t or 'roof:window' in t:
            yield encode(47,p,a=1 if t.get('generator:source')=='solar' else 2 if 'man_made' in t else 3)
        else:
            typ={'flat':1,'gabled':2,'hipped':3,'mansard':4,'pyramidal':5,'skillion':6,'dome':7}.get(t.get('roof:shape'),0)
            angle=int(max(0,min(75,number(t.get('roof:angle')))))
            direction=t.get('roof:direction','')
            compass=['N','NE','E','SE','S','SW','W','NW']
            bearing=compass.index(direction)*45 if direction in compass else int(number(direction,-1))
            yield encode(46,p,a=typ+angle*8,b=bearing,name=t.get('roof:material',''))
    for row in load('roads'):
        t=row['tags']
        if not any(k.startswith('parking:') for k in t):continue
        pts=[point(o) for o in row.get('geometry',[]) if o]
        for side,sign in [('left',-1),('right',1)]:
            orient=t.get('parking:'+side+':orientation',t.get('parking:both:orientation',t.get('parking:lane:'+side,t.get('parking:lane:both',''))))
            kind={'parallel':4,'diagonal':5,'perpendicular':6}.get(orient)
            if not kind:continue
            for p,q in zip(pts,pts[1:]):
                if inside(p) and math.dist(p,q)>4:yield encode(45,p,q,kind,sign)
    for row in load('shops'):
        t=row['tags']
        pos=row.get('center',row)
        if 'lat' not in pos:continue
        p=point(pos)
        if not inside(p) or not t.get('name'):continue
        shop=t.get('shop')
        typ={'cafe':1,'fast_food':2,'restaurant':2,'pub':2,'bar':2,'pharmacy':3,'bank':5,'cinema':5}.get(t.get('amenity'),4 if shop else 0)
        if typ:yield encode(49,p,a=typ,name=t['name'][:42],values=schedule(t.get('opening_hours','')) or b'')
def generate(i,folder,seed=False):
    from collections import Counter
    files={k:fetch(i,k,folder,60 if seed else 7) for k in filters}
    for k in ['roads','shops']:
        file=(cache/'CityLife' if seed else folder)/f'{k}{i}.gz'
        if not file.exists():
            import city_survey
            city_survey.survey(i,folder)
        files[k]=file
    rows=list(records(i,files))
    counts=Counter(r[0] for r in rows)
    print(i,counts,flush=True)
    if any(not counts[k] for k in [42,43,44,45,46]):raise ValueError('Incomplete streets')
    return packed(rows)
