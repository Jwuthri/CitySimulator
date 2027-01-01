"""Companion section in the Life street snapshot. Way numbers use the same edition."""
from street_almanac import encode
from street_sources import inside
from city_profiles import project
import re

def road_details(tags):
    """Extra OSM attributes packed into the existing per-way sign record."""
    flags=0
    quality=tags.get('smoothness')
    if quality in ('excellent','good'):flags|=1<<11
    if quality in ('intermediate','bad','very_bad','horrible','very_horrible','impassable'):flags|=1<<12
    if tags.get('bridge','no')!='no':flags|=1<<13
    if tags.get('junction') in ('roundabout','circular'):flags|=1<<14
    if tags.get('lit')=='no':flags|=1<<15
    if tags.get('traffic_calming','no')!='no':flags|=1<<16
    if tags.get('highway','').endswith('_link'):flags|=1<<17
    if any(k.startswith('cycleway') and v in ('lane','track','opposite_lane','opposite_track') for k,v in tags.items()):flags|=1<<18
    if tags.get('highway') in ('motorway','trunk','motorway_link','trunk_link'):flags|=1<<19
    if tags.get('sidewalk') in ('no','none'):flags|=1<<20
    if tags.get('overtaking')=='no' or tags.get('change:lanes') in ('no|no','no|no|no'):flags|=1<<21
    if any(tags.get('parking:'+side) in ('lane','street_side','on_kerb','half_on_kerb') for side in ('left','right','both')):flags|=1<<22
    def numeric(key,suffix):
        s=tags.get(key,'').replace(',','.').strip()
        if not re.fullmatch(r'[+-]?\d{1,3}(?:\.\d+)?\s*'+suffix,s):return 0
        return float(s.rstrip('m% '))
    width=numeric('width','m?')
    grade=numeric('incline','%')
    return flags,(width if 2<=width<=40 else 0,grade if abs(grade)<=35 else 0)

def extras(i,ways,items,schedule):
    for n,row in enumerate(ways,1):
        t=row['tags']
        surface={'asphalt':1,'paved':1,'paving_stones':2,'sett':3,'cobblestone':3,'concrete':4,'concrete:plates':4,'gravel':5,'unpaved':5,'compacted':5,'dirt':5,'brick':2}.get(t.get('surface'),0)
        flags=surface
        turns=t.get('turn:lanes',t.get('turn:lanes:forward',''))
        for bit,key in enumerate(['left','through','right'],3):
            if key in turns:flags|=1<<bit
        if any('bus:lanes' in k or 'lanes:bus' in k for k in t):flags|=64
        if t.get('tunnel')=='yes':flags|=128
        if t.get('lit')=='yes':flags|=256
        if t.get('maxheight'):flags|=512
        if any(t.get('parking:'+s) in ('no','no_parking','no_stopping') for s in ['both','left','right']):flags|=1024
        dest=t.get('destination',t.get('destination:forward','')).split(';')[0]
        if not dest and flags&512:dest=t['maxheight']+' m'
        extra,dimensions=road_details(t)
        if flags or dest or extra or any(dimensions):
            yield encode(11,a=n,b=flags|extra,name=dest,q=dimensions)
    for r in items('street'):
        t=r.get('tags',{})
        if t.get('highway') not in ('traffic_signals','crossing'):continue
        p=project(i,r['lat'],r['lon'])
        if not inside(p):continue
        k={'no':1,'dots':2,'ladder':3,'lines':4,'zebra':5}.get(t.get('crossing:markings'),0)
        for bit,key in enumerate(['tactile_paving','crossing:island','button_operated','traffic_signals:sound'],3):
            if t.get(key)=='yes':k|=1<<bit
        if t.get('highway')=='traffic_signals' or t.get('crossing')=='traffic_signals':k|=128
        yield encode(12,p,a=k)
    for r in items('life'):
        t=r.get('tags',{});pos=r.get('center',r)
        if 'lat' not in pos:continue
        p=project(i,pos['lat'],pos['lon'])
        if not inside(p):continue
        a=t.get('amenity','')
        name=t.get('name',t.get('ref',''))
        if t.get('railway')=='subway_entrance':yield encode(4,p,name=name)
        elif t.get('railway')=='station' or t.get('public_transport')=='station':yield encode(6,p,name=name)
        elif a in ('school','college','university','kindergarten'):
            capacity=t.get('capacity','')
            yield encode(3,p,a=int(capacity) if capacity.isdecimal() and len(capacity)<6 else 0,b=int(a in ('college','university')),name=name)
        elif a in ('waste_disposal','recycling','waste_transfer_station'):yield encode(5,p,a=int(a=='recycling'))
        elif t.get('natural')=='tree':
            if i!=10 and i!=5:yield encode(8,p,name=t.get('genus',''))
        else:
            terrace=t.get('outdoor_seating','no')!='no'
            flags=int(t.get('delivery') in ('yes','only'))+2*int(t.get('takeaway') in ('yes','only'))+4*int(a in ('cafe','bakery') or 'shop' in t)+8*int(a in ('bar','pub'))
            hours=schedule(t.get('opening_hours','')) or b''
            yield encode(1 if terrace else 2,p,a=flags,name=name,values=hours)
