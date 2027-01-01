"""Join an independent Luna survey to the same wall by ID and image digest.

Preserve the distinction between observed shop text, matched names and inferred
geometry. A sign belongs to an opening, never a whole street or a nearby address.
"""
import gzip
from collections import defaultdict
from functools import lru_cache
import json
import math
import re
import unicodedata

from paris_luna import B, jsonlines
from draw import ROOT, xy, digest

PAINT={'black':(31,32,34),'gray':(119,117,113),'brown':(112,65,38),
       'green':(32,80,56),'blue':(37,65,116),'red':(146,39,37),
       'cream':(223,206,174),'white':(240,239,230)}


def observations():
    f=B/'signs/predictions.jsonl'
    if not f.exists():
        return {}
    path=B/'retail.jsonl'
    valid={r['key']:(r.get('sha256'),r.get('extent')) for r in
           jsonlines(path if path.exists() else B/'photos.jsonl') if r['status']=='ok'}
    extra={}
    for r in jsonlines(f):
        k=r['key']
        if not r.get('line'):
            continue
        if k in extra or k not in valid or r['sha256']!=valid[k][0]:
            raise ValueError('Sign provenance '+k)
        info=json.loads(r['line'])
        if valid[k][1]=='lower':
            # A cut-off ground floor does not establish a whole-wall finish.
            info.update(skin='unknown',columns=0,bands=0)
        info['job']=r['job']
        extra[k]=info
    detailed=B/'lettering/predictions.jsonl'
    if detailed.exists() and (B/'letters.jsonl').exists():
        reads=list(jsonlines(detailed))
        manifest={s['key']:s for s in jsonlines(B/'letters.jsonl') if s['status']=='ok'}
        for r in reads:
            frame=manifest[r['key']]
            if not r.get('line'):
                continue
            name=clean(json.loads(r['line']))
            if not name:
                continue
            point=extra[frame['wall']]['shops'][frame['index']]
            if clean(point['sign']):
                continue
            if frame['sha256']!=r['sha256'] or digest(B/frame['path'])!=r['sha256']:
                raise ValueError('Incorrect detail provenance '+r['key'])
            point.update(sign=name,detailJob=r['job'],detailKey=r['key'])
    return extra


def clean(raw):
    text=' '.join(unicodedata.normalize('NFC',raw).split())
    if (len(text)>40 or sum(c.isalpha() for c in text)<2 or
        any(not (c.isalpha() or c in " -&.'’·") for c in text) or
        re.search(r'(?i)^(unknown|n/a|none|unreadable|illisible|null)$|www\.|\.fr\b|\.com\b',text)):
        return ''
    return text


def rgb(text):
    return tuple(bytes.fromhex(text))


def nearest(text):
    return min(PAINT,key=lambda k:sum((a-b)**2 for a,b in zip(rgb(text),PAINT[k])))


def paint(text):
    # Zero is reserved by the runtime for absent evidence.
    return max(1,int(text,16))


def place_shops(site,ob):
    w=site['width']
    old=site['openings']
    spans=[]
    for shop in sorted(ob['shops'],key=lambda s:s['left']):
        left=max(.012,(shop['left']*.01)*1.03-.015)
        right=min(.988,(shop['right']*.01)*1.03-.015)
        if spans:
            left=max(left,spans[-1]['right']+.103/w)
        if (right-left)*w<.99:
            continue
        candidate=max(old,key=lambda s:min(s['right'],right)-max(s['left'],left),default=None)
        target=dict(kind='display',left=round(left,5),right=round(right,5),trim=nearest(shop['paint']),
                    enamel=paint(shop['paint']),ink=paint(shop['letters']),arch=False,
                    canopy=nearest(shop['paint']) if shop['canopy'] else 'none',inscription=clean(shop['sign']))
        if shop.get('detailJob'):
            target.update(detailKey=shop['detailKey'],detailJob=shop['detailJob'])
        if candidate and min(candidate['right'],right)>max(candidate['left'],left):
            if 'glaze' in candidate:
                target['glaze']=candidate['glaze']
            if candidate['kind']=='shutter':
                target['kind']='shutter'
        spans.append(target)
    if not spans:
        return
    # Keep independent doors and windows where they fit. Don't project
    # residential bars or mouldings across continuous shop glazing.
    others=[]
    for op in old:
        lo,hi=op['left'],op['right']
        x=(lo+hi)/2
        for span in spans:
            if span['left']<=x<=span['right']:
                lo=hi
                break
            if x<span['left']:
                hi=min(hi,span['left']-.092/w)
            else:
                lo=max(lo,span['right']+.092/w)
        if (hi-lo)*w>=.65 and (hi-lo)>.45*(op['right']-op['left']):
            others.append(dict(op,left=round(lo,5),right=round(hi,5)))
    site.update(openings=sorted(others+spans,key=lambda o:o['left']),groundUse='shops')


def folded(text):
    """Compare names without changing the recorded spelling or lettering."""
    text=text.casefold().replace('œ','oe').replace('æ','ae')
    return ''.join(c for c in unicodedata.normalize('NFKD',text) if c.isalnum())


def street_store(tags):
    if (tags.get('shop') in ('vacant','no','disused','closed') or
        tags.get('amenity') in ('parking','parking_entrance','atm','recycling',
                                'charging_station','bicycle_parking','loading_dock') or
        tags.get('building')=='construction'):
        return False
    # A multilevel store can have a street entrance. Reject only explicit
    # off-ground listings, retaining mixed and ambiguous level designations.
    levels=[]
    for field in ('level','addr:floor'):
        for part in re.split('[;,]',tags.get(field,'')):
            part=part.strip()
            if not part:
                continue
            if not re.fullmatch(r'[+-]?\d+(?:\.\d+)?',part):
                return True
            levels.append(float(part))
    return not levels or 0 in levels


def address_key(street,number):
    # Keep ranges and compound house numbers out of the conflict test.
    # Treat 4, 4 bis and 4 B as plausible matches on one parcel.
    m=re.fullmatch(r'\s*(\d+)\s*(?:bis|ter|quater|[a-z])?\s*',number,re.I)
    return (folded(street),int(m[1])) if street and m else None


@lru_cache(maxsize=1)
def address_points():
    # The full inventory is independent of which façades have been compiled.
    # Include all wings and sides, including nearby matches as vetoes.
    result=defaultdict(list)
    for path in (B/'inventory_paris.jsonl',B/'inventory_world.jsonl'):
        for wall in jsonlines(path):
            for a in wall['addresses']:
                key=address_key(a.get('street'),a['text'].split()[0])
                if key:
                    result[key].append((wall['seed'],a['match']=='inside',xy(a['lon'],a['lat'])))
    return result


def address_conflict(wall,pos,address):
    if not address or not any(a['match']=='inside' for a in wall.get('addresses',())):
        return False
    points=address_points().get(address,())
    # Withhold the map label only for a distant positive match on another
    # building. A corner, nearby entrance or ambiguous address cannot veto it.
    return (any(inside for _,inside,_ in points)
            and all(seed!=wall['seed'] and math.dist(pos,point)>30 for seed,_,point in points))


@lru_cache(maxsize=1)
def pins():
    result={}
    with gzip.open(ROOT/'Build/inputs/CityLife/shops5.gz') as stream:
        for el in json.load(stream)['elements']:
            pt=el.get('center',el)
            tags=el.get('tags',{})
            if 'lon' in pt and tags.get('name'):
                key=f"https://www.openstreetmap.org/{el['type']}/{el['id']}"
                address=address_key(tags.get('addr:street'),tags.get('addr:housenumber',''))
                result[key]=(xy(pt['lon'],pt['lat']),address,street_store(tags))
    return result


def sign_anchors(wall,site,shops):
    # Project the actual POI onto its matched frontage. A block can have
    # several businesses, and individual businesses can have multiple bays.
    anchors=[]
    start=wall['left']
    dx=wall['right'][0]-start[0]
    dz=wall['right'][1]-start[1]
    for p in wall['places']:
        if p['match']!='inside' or p['text'] not in site['places']:
            continue
        pin=pins().get(p.get('source'))
        if pin is None or p.get('frontDistance',0)>14:
            continue
        pos,address,store=pin
        t=((pos[0]-start[0])*dx+(pos[1]-start[1])*dz)/(dx*dx+dz*dz)
        if -.08<=t<=1.08:
            anchors.append((t,p['text'],not store or address_conflict(wall,pos,address)))
    candidates=[]
    for i,op in enumerate(shops):
        for x,name,blocked in anchors:
            gap=max(0,op['left']-x,x-op['right'])*wall['width']
            if gap<=1.25:
                candidates.append((gap,abs(x-(op['left']+op['right'])/2),i,name,blocked))
    chosen={}
    used=set()
    for _,_,i,name,blocked in sorted(candidates):
        if i not in chosen and name not in used:
            # Reserve even an ineligible pin's closest bay. Filtering pins
            # before matching would slide a neighbour's sign into its place.
            chosen[i]=(name,blocked)
            used.add(name)
    # Assign positions first. Discarding a duplicate must not push another
    # tenant into a different opening. The validator also calls this on already
    # dressed walls, so previously mapped signs must not veto themselves.
    observed={folded(op['inscription']) for op in shops
              if op.get('inscription') and op.get('signSource')!='mapped'}
    seen=set(observed)
    output={}
    for i,(name,blocked) in sorted(chosen.items()):
        if shops[i].get('inscription') and shops[i].get('signSource')!='mapped':
            continue
        label=folded(name)
        if not label or label in seen or any(len(a)>=4 and a in label for a in seen):
            continue
        seen.add(label)
        if blocked or (len(label)>=4 and any(label in a for a in observed)):
            continue
        output[i]=name
    return output


def dress(site,site_attr,ob,shared,stat,wall):
    """Rebuild signage only from this wall. One continuous skin may turn a corner."""
    w=site['width']
    if ob:
        site['surveyJob']=ob['job']
        stat['additional_survey']+=1
        place_shops(site,ob)
    shape=ob.get('skin') if ob else None
    if shape not in ('glass','ribbon'):
        if site_attr.get('wall_material')=='glass':
            shape='glass'
        elif shape in (None,'unknown') and shared:
            shape=shared['skin']
    if shape in ('glass','ribbon'):
        source=ob if ob and ob['skin']==shape else shared or {}
        n=source.get('columns',0) if source is ob else 0
        if not n or not .53<w/n<3.6:
            n=round(w/1.59)
        h=site['eave']
        floors=source.get('bands',0)
        if not floors or not .57<h/floors<4.55:
            floors=round(h/(1.34 if shape=='glass' else 3.02))
        site.update(skin=shape,panels=min(64,max(1,n)),bands=min(64,max(1,floors)),
                    dormers='none',pilasters=False,cornice='plain')
        stat[shape]+=1
    elif shape=='modern' or (site_attr.get('usage') in ('medical','education') and site['basis']=='inferred'):
        site.update(skin='modern',pilasters=False,cornice='plain',ornament='minimal')
        for r in site['rows']:
            r['crown']='plain'
            if site['basis']=='inferred':
                r.update(rail='none',shutters='none')
    shops=[o for o in site['openings'] if o['kind'] in ('display','shutter')]
    mapped=site['places']
    anchors=sign_anchors(wall,site,shops) if shops and mapped else {}
    for i,op in enumerate(shops):
        if op.get('signSource')=='mapped':
            op.pop('inscription',None)
            op.pop('signSource')
        if op.get('inscription'):
            op['signSource']='detail' if 'detailJob' in op else 'photo'
            stat['sign_text_'+op['signSource']]+=1
            continue
        name=anchors.get(i)
        # A single mapped tenant can be around the corner or deep inside
        # the parcel. A vacant fascia is not evidence for its location.
        if name:
            op.update(inscription=name,signSource='mapped')
            stat['sign_text_mapped']+=1
    stat['fronts_with_shops']+=int(bool(shops))
    stat['shops']+=len(shops)
    stat['fronts_with_labels']+=int(any(o.get('inscription') for o in shops))


def repeated_labels(conflicts, inventory):
    """Never echo a distinctive sign onto the next bay through the POI layer.

    Only consider a single nearby pin on an aligned, adjoining frontage. A
    corner can legitimately have the same sign on two different streets.
    """
    repeated={}
    for hit in conflicts:
        candidates=[p for p in hit['candidates'] if p['distance_m']<=7.5 and p['frontage_gap_m']<=1.8]
        if len(candidates)!=1:
            continue
        peer=candidates[0]
        a,b=inventory[hit['key']],inventory[peer['wall']]
        def direction(s):
            return [(r-l)/s['width'] for l,r in zip(s['left'],s['right'])]
        if sum(u*v for u,v in zip(direction(a),direction(b)))<.96:
            continue
        repeated[peer['wall'],peer['name']]=hit['key']
    return repeated


def withhold_echoes(folder,package,groups,stats):
    from paris_sign_conflicts import audit
    inventory={s['key']:s for group in groups.values() for s in group}
    repeated=repeated_labels(audit(folder,10)['conflicts'],inventory)
    temp=package.with_suffix('.tmp')
    with package.open() as old, temp.open('w') as final, (folder/'withheld.jsonl').open('w') as log:
        for line in old:
            if '"signSource":"mapped"' not in line:
                final.write(line)
                continue
            row=json.loads(line)
            key=row['key']
            c=stats[inventory[key]['arr']]
            changed=False
            for op in row['openings']:
                if op.get('signSource')!='mapped':
                    continue
                observed=repeated.get((key,op['inscription']))
                if observed:
                    print(json.dumps(dict(key=key,observed=observed,mapped=op.pop('inscription'))),file=log)
                    op.pop('signSource')
                    c['sign_text_mapped']-=1
                    c['suppressed_map_echoes']+=1
                    changed=True
            if changed:
                if not any(op.get('inscription') for op in row['openings']):
                    c['fronts_with_labels']-=1
                line=json.dumps(row,ensure_ascii=False,allow_nan=False,separators=(',',':'))+'\n'
            final.write(line)
    temp.replace(package)
