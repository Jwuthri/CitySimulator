"""Companion section in the Life street snapshot. Way numbers use the same edition."""
from street_almanac import encode
from street_sources import inside
from city_profiles import project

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
        if flags or dest:yield encode(11,a=n,b=flags,name=dest)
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
