"""Regional GTFS extracts for the six international Live maps. No API keys."""
import bisect
import csv
import datetime as dt
import gzip
import io
import itertools
import json
import math
import os
import struct
import sys
import zipfile
from collections import defaultdict
from pathlib import Path
from zoneinfo import ZoneInfo

import requests
from shapely.geometry import LineString, Point
from shapely.ops import substring
from regions import regions, config, mercator

SOURCES={
    6:dict(sfmta='https://muni-gtfs.apps.sfmta.com/data/muni_gtfs-current.zip',
           bart='https://www.bart.gov/dev/schedules/google_transit.zip'),
    7:dict(nygtfs='https://rrgtfsfeeds.s3.amazonaws.com/gtfs_subway.zip',
           nyb='https://rrgtfsfeeds.s3.amazonaws.com/gtfs_m.zip',
           ferry='https://nycferry.connexionz.net/rtt/public/utility/gtfs.aspx'),
    8:dict(londong='https://github.com/catenarytransit/gtfs-gb-splitter/releases/download/latest/greater_london.zip'),
    9:dict(tokyogtfs='https://api-public.odpt.org/api/v4/files/Toei/data/Toei-Train-GTFS.zip',
           toeibus='https://api-public.odpt.org/api/v4/files/Toei/data/ToeiBus-GTFS.zip'),
    10:dict(fgc='https://www.fgc.cat/google/google_transit.zip',tbs='https://opendata.tram.cat/GTFS/zip/TBS.zip',tbx='https://opendata.tram.cat/GTFS/zip/TBX.zip',
            amb='https://www.ambmobilitat.cat/OpenData/google_transit.zip',
            tmb2359='https://files.mobilitydatabase.org/mdb-2359/latest.zip'),
    11:dict(dxb='https://gitlab.com/Lach-anonym/dubai-gtfs/-/jobs/artifacts/main/raw/gtfs.zip?job=download-republish-gtfs')
}
BUS={"toeibus","amb","tmb2359"}
ZONES=['America/Los_Angeles','America/New_York','Europe/London','Asia/Tokyo','Europe/Madrid','Asia/Dubai']
MODES={0:3,1:0,2:4,3:2,4:1,5:3,11:2,12:0}
DAYS=['monday','tuesday','wednesday','thursday','friday','saturday','sunday']


def rows(z,name):
    key=name+'.txt'
    if key in z.namelist():
        with z.open(key) as raw:
            yield from csv.DictReader(io.TextIOWrapper(raw,'utf-8-sig',newline=''))


def seconds(t):
    h,m,s=map(int,t.split(':'))
    return h*3600+m*60+s


def service(z,day):
    def parse(s):
        return dt.datetime.strptime(s,'%Y%m%d').date()
    cal=list(rows(z,'calendar'))
    dates=list(rows(z,'calendar_dates'))
    periods=[(parse(c['start_date']),parse(c['end_date'])) for c in cal]
    periods.extend((parse(c['date']),)*2 for c in dates if c['exception_type']=='1')
    end=min(day+dt.timedelta(days=29),max(p[1] for p in periods))
    start=max(end-dt.timedelta(days=33),min(p[0] for p in periods))
    if end<start:return None
    masks=defaultdict(int)
    for c,(a,b) in zip(cal,periods):
        for i in range((end-start).days+1):
            d=start+dt.timedelta(days=i)
            if a<=d<=b and c[DAYS[d.weekday()]]=='1':masks[c['service_id']]|=1<<i
    for c in dates:
        i=(parse(c['date'])-start).days
        if 0<=i<64:
            if c['exception_type']=='1':masks[c['service_id']]|=1<<i
            else:masks[c['service_id']]&=~(1<<i)
    return start,end,masks


def ordered_stops(geom,coords):
    """Resolve repeated streets and loop terminals without operator distances."""
    points=list(geom.coords)
    edges=[]
    offset=0.
    for a,b in zip(points,points[1:]):
        length=math.dist(a,b)
        if length:
            edges.append((*a,(b[0]-a[0])/length,(b[1]-a[1])/length,length,offset))
            offset+=length
    # For each projection keep the cheapest strictly earlier predecessor.
    # Both lists are in distance order, so this is linear per stop.
    states=[(-1.,0.,None)]
    for x,y in coords:
        following=[]
        best=None
        i=0
        for u,v,dx,dy,length,start in edges:
            t=max(0,min(length,(x-u)*dx+(y-v)*dy))
            at=start+t
            error=(x-u-t*dx)**2+(y-v-t*dy)**2
            if error>80**2:continue
            while i<len(states) and states[i][0]<at:
                if best is None or states[i][1]<best[1]:best=states[i]
                i+=1
            if best is not None:following.append((at,best[1]+error,best))
        if not following:return None
        states=following
    state=min(states,key=lambda item:item[1])
    result=[]
    while state[2] is not None:
        result.append(state[0])
        state=state[2]
    return result[::-1]


# OpenStreetMap contributors via OpenFreeMap 14/10709/7005, in Dubai
# survey metres. The westbound flyover starts beyond the clipped tile set.
# The legacy RTA centre line instead cuts across the middle of the loop.
DUBAI_RAMP=LineString([
    (7975,4841),(7988,4858),(8002,4874),(8021,4888),(8030,4895),(8054,4905),
    (8066,4908),(8092,4914),(8121,4916),(8142,4919),(8165,4925),(8177,4929),
    (8206,4944),(8225,4958),(8243,4975),(8257,4991),(8269,5008),(8273,5017),
    (8279,5037),(8281,5057),(8281,5074),(8279,5086),(8275,5100),(8271,5107),
    (8256,5127),(8244,5139),(8213,5162),(7967,5345)])

def dubai_flyover(geom,pos):
    entry,exit=(Point(DUBAI_RAMP.coords[i]) for i in (0,-1))
    if geom.distance(entry)>6 or geom.distance(exit)>6:return geom,pos
    a,b=geom.project(entry),geom.project(exit)
    if not 675<b-a<700 or any(a<m<b for m in pos):return geom,pos
    if substring(geom,a,b).bounds[2]>=8184:return geom,pos
    before=substring(geom,0,a)
    after=substring(geom,b,geom.length)
    merged=LineString([*before.coords,*list(DUBAI_RAMP.coords)[1:-1],*after.coords])
    extra=merged.length-geom.length
    return merged,[m if m<=a else m+extra for m in pos]


def dubai_express(geom,pos,opposite):
    """Repair the legacy E100 sea crossing using the other RTA carriageway.

    Only swap the stop-free interval bracketed by matching geometry. The
    player selects legal forward lanes rather than driving the reverse lane.
    """
    if opposite is None or len(pos)!=3:return geom,pos
    start=geom.project(Point(-9857,-10513))
    finish=geom.project(Point(6051,8044))
    if not 0<start<finish<pos[1] or finish-start<30000:return geom,pos
    if any(geom.distance(Point(p))>3 for p in [(-9857,-10513),(75,4102),(51,8065),(5960,7984)]):
        return geom,pos
    a,b=geom.interpolate(start),geom.interpolate(finish)
    if max(opposite.distance(a),opposite.distance(b))>80:return geom,pos
    mid=substring(opposite,opposite.project(a),opposite.project(b))
    if not 20000<mid.length<27000:return geom,pos
    # Converge to the published station approach over the last 350 m.
    mid=substring(mid,0,mid.length-350)
    merged=LineString([*substring(geom,0,start).coords,*mid.coords,*substring(geom,finish,geom.length).coords])
    return merged,[0.,pos[1]+merged.length-geom.length,merged.length]


def compile_feed(z,world,day,tag):
    coverage=service(z,day)
    if not coverage:return
    start,end,masks=coverage
    size,x,y,_=config(world)
    def xy(lat,lon):
        a,b=mercator(float(lat),float(lon))
        return round(4088+(a-x)*size,2),round(4088+(y-b)*size,2)
    def inside(p,r=4520):
        return max(abs(p[0]-4088),abs(p[1]-4088))<r
    stops={s['stop_id']:(s['stop_name'],xy(s['stop_lat'],s['stop_lon'])) for s in rows(z,'stops') if s['stop_lat'] and s['stop_lon']}
    routes={}
    for row in rows(z,'routes'):
        m=MODES.get(int(row['route_type']))
        if m is None or tag in BUS and m!=2:continue
        color=(row.get('route_color') or '').strip().lstrip('#')
        name=(row.get('route_short_name') or row.get('route_long_name') or row['route_id']).strip()[:36]
        if tag=='tokyogtfs':name={'1':'Asakusa','2':'Mita','3':'Shinjuku','4':'Oedo'}.get(row['route_id'],name)
        routes[row['route_id']]=(m,name,int(color,16) if len(color)==6 else [0x71cbee,0x57e1bc,0xff8864,0x75ddb7,0xc393f4][m])
    trips={r['trip_id']:(routes[r['route_id']],masks[r['service_id']],r.get('shape_id',''))
           for r in rows(z,'trips') if r['route_id'] in routes and masks[r['service_id']]}
    # Most stop_times files are sorted. Keep only the part within the map
    # plus the neighbouring stops for trains that enter or leave the frame.
    near={sid for sid,(_,p) in stops.items() if inside(p)}
    paths=defaultdict(list)
    calls=defaultdict(list)
    with z.open('stop_times.txt') as raw:
        reader=csv.reader(io.TextIOWrapper(raw,'utf-8-sig',newline=''))
        head=next(reader)
        t,s,q,a,d=(head.index(field) for field in ('trip_id','stop_id','stop_sequence','arrival_time','departure_time'))
        dist=head.index("shape_dist_traveled") if world==11 and "shape_dist_traveled" in head else None
        for r in reader:
            if not r or r[t] not in trips or r[s] not in stops or not r[a]:continue
            if world==11 or inside(stops[r[s]][1],8000):
                measure=float(r[dist]) if dist is not None and r[dist] else None
                calls[r[t]].append((int(r[q]),r[s],r[a],r[d] or r[a],measure))
    for tid,trip in calls.items():
        trip.sort()
        indices=[i for i,r in enumerate(trip) if r[1] in near]
        if not indices:continue
        trip=trip[max(0,indices[0]-1):indices[-1]+2]
        if len(trip)<2:continue
        line,mask,shape=trips[tid]
        first=seconds(trip[0][3])
        times=[seconds(u)-first for r in trip[1:-1] for u in r[2:4]]
        last=seconds(trip[-1][2])-first
        if not 0<last<65536 or any(x<0 or x>last for x in times):continue
        paths[line,shape,tuple(r[1] for r in trip),tuple(r[4] for r in trip) if world==11 else ()].append((mask,first,last,*times))
    del calls,trips
    shapes={k[1]:[] for k in paths if k[1]}
    if world==11 and '3051:3' in shapes:shapes.setdefault('3051:11',[])
    for r in rows(z,'shapes'):
        if r['shape_id'] in shapes:
            shapes[r['shape_id']].append((int(r['shape_pt_sequence']),xy(r['shape_pt_lat'],r['shape_pt_lon']),float(r.get('shape_dist_traveled') or 0) if world==11 else 0))
    lines={key:LineString([p for _,p,_ in sorted(points)]) for key,points in shapes.items() if len(points)>1}
    result=[]
    linear={}
    if world==11:
        for key,geom in lines.items():
            values=[v for _,_,v in sorted(shapes[key])]
            if values[-1]>0 and all(a<=b for a,b in zip(values,values[1:])):
                points=list(geom.coords)
                linear[key]=(values,list(itertools.accumulate([0]+[math.dist(a,b) for a,b in zip(points,points[1:])])))
    for (line,shape,ids,distances),runs in paths.items():
        coords=[stops[j][1] for j in ids]
        geom=lines.get(shape)
        if geom is not None:
            # On a loop the closest point to the terminal may be the
            # departure. Interpolate the operator's chainage instead.
            if shape in linear and all(d is not None for d in distances):
                units,metres=linear[shape]
                def locate(v):
                    k=bisect.bisect_right(units,v)
                    if k==0:return 0.
                    if k>=len(units):return metres[-1]
                    u=(v-units[k-1])/(units[k]-units[k-1])
                    return metres[k-1]+u*(metres[k]-metres[k-1])
                measures=list(map(locate,distances))
            else:
                measures=[geom.project(Point(p)) for p in coords]
                if tag in BUS and any(a>=b for a,b in zip(measures,measures[1:])):
                    measures=ordered_stops(geom,coords) or measures
            if all(a<=b for a,b in zip(measures,measures[1:])) and measures[-1]-measures[0]>10:
                geom=substring(geom,measures[0],measures[-1])
                pos=[v-measures[0] for v in measures]
            else:geom=None
        if geom is None:
            # Do not invent water crossings with a straight line through land.
            if line[0]==1:continue
            geom=LineString(coords)
            pos=list(itertools.accumulate([0]+[math.dist(a,b) for a,b in zip(coords,coords[1:])]))
        if world==11 and line[0]==2:
            geom,pos=dubai_flyover(geom,pos)
            if line[1]=='E100' and shape=='3051:3':
                geom,pos=dubai_express(geom,pos,lines.get('3051:11'))
        if not 10<geom.length<140000 or len(geom.coords)>65535:continue
        result.append((line,list(geom.coords),[(stops[s][0],v) for s,v in zip(ids,pos)],runs))
    print(tag,start,end,len(result),'paths',sum(len(p[-1]) for p in result),'runs',flush=True)
    if result:return start,end,result


def build(world,root,output,download=True):
    day=dt.datetime.now(ZoneInfo(ZONES[world-6])).date()
    feeds=[]
    for tag,url in SOURCES[world].items():
        file=root/tag
        try:
            if download or not file.exists():
                with requests.get(url,stream=True,timeout=90) as res:
                    res.raise_for_status()
                    with file.open('wb') as out:
                        for block in res.iter_content(262144):
                            out.write(block)
                            if out.tell()>260000000:raise ValueError('oversized GTFS')
            with zipfile.ZipFile(file) as z:
                if sum(f.file_size for f in z.infolist())>1800000000:raise ValueError('oversized GTFS content')
                feed=compile_feed(z,world,day,tag)
                if tag in BUS and not feed:raise ValueError("empty bus feed")
                if feed:feeds.append((tag,*feed))
        except Exception as exc:
            print(tag,exc,flush=True)
            if download or tag in BUS or tag==next(iter(SOURCES[world])):raise
    if not feeds:raise ValueError('missing timetable')
    first,last=feeds[0][1:3]
    paths=[]
    tags=[]
    for tag,a,b,ps in feeds:
        if tag in BUS:
            # Fill days outside the published calendar with the nearest
            # available matching weekday, never a different weekday.
            def remap(mask):
                bits=0
                for k in range((last-first).days+1):
                    j=(first-a).days+k
                    if j<0:j%=7
                    if j>(b-a).days:j-=7*((j-(b-a).days+6)//7)
                    if j>=0 and mask&(1<<j):bits|=1<<k
                return bits
            mapped={run[0]:0 for *_,runs in ps for run in runs}
            for key in mapped:mapped[key]=remap(key)
            ps=[(line,shape,stops,[(mapped[mask],*times) for mask,*times in runs])
                for line,shape,stops,runs in ps]
            a,b=first,last
        if b<first or a>last:continue
        tags.append(tag)
        shift=(a-first).days
        for line,shape,stops,runs in ps:
            adjusted=[]
            for mask,*times in runs:
                mask=(mask<<shift if shift>=0 else mask>>-shift)&((1<<((last-first).days+1))-1)
                if mask:adjusted.append((mask,*times))
            if adjusted:paths.append((line,shape,stops,adjusted))
    lines=sorted(set(p[0] for p in paths))
    if not lines:raise ValueError('no service on map')
    with gzip.open(output/f'World{world}.bin','wb',compresslevel=5) as out:
        def write(fmt,*v):out.write(struct.pack('<'+fmt,*v))
        def text(value):
            b=value.encode()
            write('H',len(b));out.write(b)
        write('4siBBH',b'LPT1',int(first.strftime('%Y%m%d')),0,(last-first).days,len(lines))
        for mode,name,color in lines:
            write('Bi',mode,color);text(name)
        write('ii',len(paths),sum(len(p[-1]) for p in paths))
        for line,shape,stops,runs in paths:
            write('HHH',lines.index(line),len(shape),len(stops))
            for p in shape:write('ff',*p)
            for stop,v in stops:text(stop);write('f',v)
            write('i',len(runs))
            for run in runs:write('Qi'+'H'*(len(run)-2),*run)
    return dict(date=str(day),chainage=world==11,flyover=world==11,express=world==11,tmb_current=world==10,feeds=tags,first=str(first),last=str(last))


if __name__=='__main__':
    root=Path('Build/inputs/World')
    root.mkdir(exist_ok=True,parents=True)
    for i in map(int,sys.argv[1:]):
        print(build(i,root,Path('Assets/StreamingAssets/Regions'),False),flush=True)


def update(world,root,seed,force=False):
    """Only publish complete, immutable local editions. Preserve the last good one."""
    import shutil
    import tempfile
    import time
    from world_streets import streets
    from world_counts import counts
    pointer=root/'current.txt'
    old=root/pointer.read_text().strip() if pointer.exists() else seed
    if not old.is_dir() or old.parent!=root:old=seed
    now=dt.datetime.now(ZoneInfo(ZONES[world-6])).date()
    origin=dt.date(2026,12,29 if world in (6,7) else 30)
    meta=json.loads((old/'edition.json').read_bytes()) if old!=seed else dict(date=str(origin),streets=str(origin))
    due=(world==10 and not meta.get("tmb_current")) or (world==11 and not meta.get("express")) or not BUS.intersection(SOURCES[world]).issubset(meta.get('feeds',[])) or (now-dt.date.fromisoformat(meta['date'])).days>=1
    weekly=(now-dt.date.fromisoformat(meta['streets'])).days>=7
    if not (force or due or weekly):
        print('Current',world,meta)
        return
    with tempfile.TemporaryDirectory(dir=root) as path:
        work=Path(path)
        out=work/'edition'
        out.mkdir()
        fresh=build(world,work,out)
        fresh['streets']=meta['streets']
        if weekly or force:
            streets(world,work,out)
            fresh['streets']=str(now)
        else:
            for file in [f'Bikes{world}.bin',f'Places{world}.json']:shutil.copyfile(old/file,out/file)
        if world in (7,8):
            file=f'Counts{world}.json'
            if weekly or force:
                try:counts(world,work,out)
                except Exception as e:print("Using prior traffic estimates",e)
            if not (out/file).exists():shutil.copyfile(old/file,out/file)
        (out/'edition.json').write_text(json.dumps(fresh))
        name=f'city{world}-{int(time.time())}'
        out.rename(root/name)
        temp=work/'current.txt'
        temp.write_text(name)
        os.replace(temp,pointer)
        for folder in root.glob(f'city{world}-*'):
            if folder.name!=name and folder!=old and folder.is_dir():shutil.rmtree(folder)
        print(world,fresh)
