"""Independent, per-city regional downloads for Live mode."""
from regions import regions
from datetime import date
from pathlib import Path
import json,math,time,requests,os,sys,gzip
from urllib.parse import quote


def box(i):
    _,a,b,*_=regions[i]
    d=.037/math.cos(math.radians(a))
    return f'({a-.037:.5f},{b-d:.5f},{a+.037:.5f},{b+d:.5f})'

def survey(i,folder):
    import gc
    years='|'.join(str(y) for y in range(date.today().year-3,date.today().year+1))
    for name,filters,out in [
        ('life',['node["railway"="subway_entrance"]','node["railway"="station"]','node["public_transport"="station"]','nwr["amenity"~"^(school|kindergarten|college|university|waste_disposal|recycling|waste_transfer_station|loading_dock|post_office)$"]','nwr["outdoor_seating"]["outdoor_seating"!="no"]','nwr["amenity"~"^(restaurant|cafe|fast_food|food_court|ice_cream|bar|pub)$"]','nwr["shop"~"^(supermarket|convenience|bakery)$"]','node["natural"="tree"]["genus"]'],'out center;'),
        ('change',[f'way["building"]["start_date"~"^({years})"]','way["demolished:building"]','way["building"="demolished"]'], 'out geom;'),
        ('fleet',['nwr["amenity"~"^(charging_station|taxi|motorcycle_parking|loading_dock)$"]','nwr["building"~"^(demolished|ruins)$"]','nwr["demolished:building"]','nwr["landuse"="brownfield"]'],'out center;'),
        ('rules',['relation["type"="restriction"]','node["barrier"="bollard"]','node["highway"="bus_stop"]','node["highway"="toll_gantry"]','node["barrier"="toll_booth"]'], 'out;'),
        ('street',['node["amenity"~"^(bench|drinking_water|waste_basket|bicycle_parking|fountain|shelter|parking_entrance)$"]','node["highway"~"^(crossing|street_lamp|traffic_signals|stop|give_way)$"]'], 'out;'),
        ('shops',['nwr["opening_hours"]["amenity"]','nwr["opening_hours"]["shop"]','nwr["amenity"="parking"]','nwr["highway"="construction"]','nwr["landuse"="construction"]','nwr["building"="construction"]','nwr["barrier"="toll_booth"]'],'out center;'),
        ('roads',['way["highway"~"^(primary|secondary|tertiary|trunk|motorway|residential|unclassified|living_street|service|.*_link)$"]'],'out geom;')]:
        dest=folder/f'{name}{i}.gz'
        if dest.exists():continue
        q='[out:json][timeout:60];('+''.join(x+box(i)+';' for x in filters)+');'+out
        try:
            r=requests.get('https://overpass-api.de/api/interpreter?data='+quote(q,safe=''),timeout=105,headers={'User-Agent':'Tidehaven City Simulator local research/1.0'})
            print(i,name,r.status_code,len(r.content),r.text[:100] if not r.ok else '',flush=True)
            r.raise_for_status()
            data=r.json()
            if ('elements' not in data or (not data['elements'] and name!='change')) or 'remark' in data:raise ValueError(data.get('remark','no streets'))
            dest.write_bytes(gzip.compress(r.content,compresslevel=3))
            del r,data
            gc.collect()
        except Exception as e:print(str(e)[:85],flush=True)
        time.sleep(11)
import re,struct
from city_profiles import project
from regions import out,cache

DAYS='Mo Tu We Th Fr Sa Su'.split()
def schedule(text):
    # 336 half-hour slots in a recurring local week. Skip conditional rules.
    mask=0
    for clause in text.split(';'):
        clause=clause.strip()
        if clause=='24/7':mask=(1<<336)-1;continue
        m=re.fullmatch(r'((?:[A-Z][a-z](?:-[A-Z][a-z])?,?\s*)*)(off|closed|[0-9:, -]+)',clause)
        if not m:continue
        days=[]
        for part in m[1].strip().split(',') if m[1] else ['Mo-Su']:
            pair=part.strip().split('-')
            if any(x not in DAYS for x in pair):continue
            a,b=DAYS.index(pair[0]),DAYS.index(pair[-1])
            days.extend((a+k)%7 for k in range((b-a)%7+1))
        for d in days:
            if m[2] in ('off','closed'):mask&=~(((1<<48)-1)<<(48*d))
            for a,b,c,e in re.findall(r'(\d{1,2}):(\d\d)\s*-\s*(\d{1,2}):(\d\d)',m[2]):
                start=int(a)*2+(int(b)+15)//30
                end=int(c)*2+(int(e)+15)//30
                if start>47 or end>48:continue
                for h in range(start,end+(48 if end<=start else 0)):mask|=1<<((d*48+h)%336)
    return mask.to_bytes(42,'little') if mask else None

kinds='unused bench street_lamp drinking_water waste_basket bicycle_parking fountain shelter parking_entrance crossing traffic_signals stop give_way bollard bus_stop toll_gantry parking construction charging_station taxi motorcycle_parking loading_dock brownfield'.split()
def compile_city(i,folder):
    def items(key):return json.load(gzip.open(folder/f'{key}{i}.gz'))['elements']
    ways=items('roads')
    ids={q['id']:k+1 for k,q in enumerate(ways)}
    roads=[];turns=[];spots=[];shops=[]
    for row in ways:
        tags=row['tags']
        def number(key):
            m=re.match(r'\d{1,3}',tags.get(key,''))
            return int(m[0]) if m else 0
        speed=number('maxspeed')
        if 'mph' in tags.get('maxspeed',''):speed=round(speed*1.609)
        direction={'yes':1,'true':1,'1':1,'-1':-1}.get(tags.get('oneway'),0)
        if tags.get('junction')=='roundabout' and 'oneway' not in tags:direction=1
        if next((tags[key] for key in ('motorcar','motor_vehicle','vehicle','access') if key in tags),'') in ('no','private'):direction=2
        p=[project(i,g['lat'],g['lon']) for g in row['geometry'] if g]
        if len(p)<2:continue
        roads.append(struct.pack('<iBBbi',ids[row['id']],min(180,speed),min(12,number('lanes')),direction,len(p))+b''.join(struct.pack('<ff',*pt) for pt in p))
    for group in ['street','rules','shops','fleet']:
        for row in items(group):
            tags=row.get('tags',{})
            if tags.get('type')=='restriction':
                r=tags.get('restriction','')
                members={x['role']:ids.get(x['ref']) for x in row['members'] if x['type']=='way'}
                if members.get('from') and members.get('to') and 'via' not in members and r.startswith(('no_','only_')) and 'motorcar' not in tags.get('except',''):
                    turns.append(struct.pack('<ii',members['from'],members['to']*(-1 if r.startswith('only_') else 1)))
                continue
            pos=row.get('center',row)
            if 'lat' not in pos:continue
            x,z=project(i,pos['lat'],pos['lon'])
            if not (0<=x<=8176 and 0<=z<=8176):continue
            if group=='shops':
                hours=schedule(tags.get('opening_hours',''))
                if hours:shops.append(struct.pack('<ff',x,z)+hours)
            kind=next((tags.get(key) for key in ('highway','amenity','barrier','landuse','building') if tags.get(key) in kinds),None)
            if 'demolished:building' in tags or tags.get('building') in ('ruins','demolished'):kind='brownfield'
            if not kind:continue
            cap=tags.get('capacity','')
            spots.append(struct.pack('<ffBH',x,z,kinds.index(kind),min(65535,int(cap)) if cap.isdigit() and cap.isascii() else 0))
    print(i,'roads turns points hours',*[len(g) for g in [roads,turns,spots,shops]],flush=True)
    if len(roads)<500 or len(spots)<200 or len(shops)<50:raise ValueError('Incomplete district')
    changed=[]
    for row in items('change'):
        from shapely.geometry import Polygon
        tags=row.get('tags',{})
        if tags.get('building') in ('construction','no','roof'):continue
        p=[project(i,g['lat'],g['lon']) for g in row.get('geometry',[]) if g]
        if len(p)<4 or p[0]!=p[-1]:continue
        poly=Polygon(p)
        if not poly.is_valid or not 50<poly.area<15000:continue
        x,z=poly.centroid.coords[0]
        if not (0<x<8176 and 0<z<8176):continue
        lo,bot,hi,top=poly.bounds
        if not (4<hi-lo<190 and 4<top-bot<190):continue
        gone='demolished:building' in tags or tags.get('building')=='demolished'
        height=re.match(r'[0-9]+(?:[.][0-9]+)?',tags.get('height',''))
        levels=re.match('[0-9]+',tags.get('building:levels',''))
        h=float(height[0]) if height else (int(levels[0])*3.2 if levels else 10)
        import numpy as np, mapbox_earcut
        triangles=mapbox_earcut.triangulate_float32(np.array(p[:-1],dtype='f4'),np.array([len(p)-1],dtype='u4'))
        if len(triangles)<3:continue
        changed.append(struct.pack('<5fi',(lo+hi)/2,(bot+top)/2,hi-lo,top-bot,-1 if gone else min(250,max(3,h)),len(p)-1)+b''.join(struct.pack('<ff',*xy) for xy in p[:-1])+struct.pack('<i',len(triangles))+triangles.astype('<i4').tobytes())
    print('building changes',i,len(changed),flush=True)
    from street_extract import extras
    public=list(extras(i,ways,items,schedule))
    print('public',i,len(public),flush=True)
    return gzip.compress(b'LIF4'+b''.join(struct.pack('<i',len(g))+b''.join(g) for g in (roads,turns,spots,shops,changed,public)),compresslevel=3)

def update(i,folder,seed):
    import city_profiles
    def season():
        import city_seasons
        return city_seasons.sample(i)
    folder.mkdir(parents=True,exist_ok=True)
    def streets():
        survey(i,folder)
        return compile_city(i,folder)
    jobs=[('Life',30,streets),('Season',28,season)]
    if i in city_profiles.functions:jobs.append(('Profile',{5:7,6:7,7:30,8:90,10:30}[i],lambda:city_profiles.generate(i,folder)))
    def terrain():
        import city_relief
        return city_relief.relief(i,seed)
    def buildings():
        import city_relief
        data,url=city_relief.plateau(folder,installed)
        (folder/'plateau-next').write_text(url)
        return data
    jobs.append(('Relief',365,terrain))
    if i==9:jobs.append(('Chiyoda',90,buildings))
    import street_sources,street_almanac
    jobs.extend([('StreetLocal',14 if i==7 else 30,lambda:street_sources.generate(i,keep_existing=installed.exists())),('Almanac',90,lambda:street_almanac.almanac(i))])
    def wards():
        import ward_tiles
        data,urls=ward_tiles.build(folder,installed)
        (folder/'wards.next').write_text(json.dumps(urls))
        return data
    if i==9:jobs.append(('TokyoWards',90,wards))
    import detail_osm,detail_local,detail_ground
    def stores():
        import detail_places
        return detail_places.generate(i)
    jobs.extend([('Locale',30,lambda:detail_local.generate(i)),
                 ('Runways',90,lambda:detail_local.runways(i)),
                 ('Climate',90,lambda:detail_ground.ground(i)),
                 ('Access',30,lambda:detail_osm.generate(i,folder)),('Fronts',30,stores)])
    for key,days,fetch in jobs:
        path=folder/(key+'.bin' if key in ('Chiyoda','TokyoWards') else f'{key}{i}.bin')
        installed=path if path.exists() else seed/path.name
        legacy=False
        if key=='Life' and path.exists():
            try:
                with gzip.open(path) as life:legacy=life.read(4)!=b'LIF4'
            except (OSError,EOFError):legacy=True
        if not legacy and installed.exists() and time.time()-installed.stat().st_mtime<days*86400:continue
        retry=folder/(key+'.attempt')
        if retry.exists() and time.time()-retry.stat().st_mtime<86400:continue
        retry.touch()
        try:
            if key=='Life':
                for group in ['rules','street','shops','roads','fleet','change','life']:
                    raw=folder/f'{group}{i}.gz'
                    if raw.exists() and time.time()-raw.stat().st_mtime>7*86400:raw.unlink()
            data=fetch()
            if installed.exists() and len(data)<installed.stat().st_size*.35:raise ValueError('Unexpected drop in coverage')
            staging=path.with_suffix('.part')
            staging.write_bytes(data)
            os.replace(staging,path)
            if key=='TokyoWards':os.replace(folder/'wards.next',folder/'wards.json')
            if key=='Chiyoda':os.replace(folder/'plateau-next',folder/'plateau-url')
        except Exception as exc:print(i,key,str(exc)[:110],flush=True)

if __name__=='__main__':
    folder=cache/'CityLife'
    folder.mkdir(parents=True,exist_ok=True)
    for i in list(map(int,sys.argv[1:])) or regions:
        survey(i,folder)
        (out/f'Life{i}.bin').write_bytes(compile_city(i,folder))
