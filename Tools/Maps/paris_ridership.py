"""Project IDFM Q2 2026 validations onto Tidehaven's Paris service patterns.

Run after live_footfall.py and regional.py using the same cached snapshots.
No validation contains a destination. Divide each station's hourly entries among
actual eligible departures, then propagate an estimated surviving load over
the ordered calls. Store estimated people and separate seat references for the playable cars.
"""
import collections as co
import datetime as dt
import io
import json
import math
import struct
from pathlib import Path
if __package__:
    from .paris_instruments import DATES, SEATS, factors, services
else:
    from paris_instruments import DATES, SEATS, factors, services

ROOT=Path(__file__).resolve().parents[2]
INPUT=ROOT/'Build/inputs/ParisHistory'
RAIL=ROOT/'Build/ParisImport'
OUT=ROOT/'Assets/StreamingAssets/Regions'
TYPES=('JOHV','JOVS','SAHV','SAVS','DIJFP')
DAY='20270108'


def profiles():
    meta=json.loads((OUT/'ParisFootfall.json').read_bytes())
    holidays=set(meta['holidays'])
    vacation=set(meta['vacation'])
    assert meta['edition']=='2026 Q2'
    days=co.defaultdict(list)
    for row in json.loads((INPUT/'daily.json').read_bytes()):
        iso=row['jour'][:10]
        assert '2026-04-01'<=iso<='2026-06-30'
        # Keep the Lorient replay and nearby stadium events out of normal traffic.
        if iso in ("2026-04-03","2026-04-08","2026-04-19","2026-04-22","2026-04-28","2026-05-02","2026-05-10","2026-05-30"):continue
        n=dt.date.fromisoformat(iso).weekday()
        cat=4 if n==6 or iso in holidays else 2*(n==5)+(iso in vacation)
        if row['entries'] and row['id_zdc']:
            days[row['id_zdc'],cat].append(row['entries'])
    hourly=co.defaultdict(lambda:[0.]*24)
    for row in json.loads((INPUT/'hourly.json').read_bytes()):
        hour=row['trnc_horr_60']
        if row['cat_jour'] in TYPES and hour and 'H' in hour and row['pourcentage_validations']:
            hourly[row['id_zdc'],TYPES.index(row['cat_jour'])][int(hour.split('H')[0])]+=row['pourcentage_validations']
    result={}
    for id in sorted({key[0] for key in days}):
        values=[]
        for cat in range(5):
            counts=days[id,cat] or days[id,cat^1 if cat<4 else 2] or days[id,0]
            shares=hourly[id,cat]
            if not sum(shares):shares=hourly[id,0]
            if not counts or not sum(shares):break
            factor=sum(counts)/len(counts)/sum(shares)
            values.extend(x*factor for x in shares)
        if len(values)==120:result[id]=values
    return meta,result


def network():
    # Mirror regional.py's stable GTFS parent-station indexing, verifying
    # each physical position before using its IDFM stop-cluster identifier.
    _,stops=json.loads((RAIL/f'calls-{DAY}.json').read_bytes())
    groups=co.defaultdict(list)
    for key,(name,x,y,parent) in sorted(stops.items()):
        groups[parent].append((float(x),float(y)))
    ids=[int(k.split(':')[-1]) for k in groups]
    with (OUT/'ParisRegion.bin').open('rb') as f:
        def read(fmt):
            s=struct.Struct('<'+fmt)
            return s.unpack(f.read(s.size))
        magic,n,count,synthetic=read('IIII')
        assert magic==0x50525331 and synthetic==1<<16
        points=[]
        for i in range(n):
            x,z,size,hall=read('iiHB')
            f.read(size)
            points.append((x,z))
        for i,coords in enumerate(groups.values()):
            lon,lat=[sum(v)/len(v) for v in zip(*coords)]
            xy=(4088+(lon-2.326)*111319.49*math.cos(math.radians(48.859)),4088+(lat-48.859)*111319.49)
            assert math.dist(xy,points[i])<max(10,abs(xy[1]-4088)*.035),(i,xy,points[i])
        trains=[]
        for _ in range(count):
            line,length=read('BH')
            calls=[read('HiiB') for _ in range(length)]
            if line<31:trains.append((line,calls))
    return points,ids,trains


def band(h):
    return 4 if h<3 or h>=20 else 0 if h<6 else 1 if h<10 else 2 if h<16 else 3


def calibrated(points,ids,trains,routes,entries):
    names=[r['name'] for r in routes]
    assert set(names)==set(SEATS)
    parent={identity:i for i,identity in enumerate(ids)}
    paths=[]
    for name,days,calls in services():
        path=[(parent[hub],hour,flags) for hub,hour,flags in calls]
        for d in days:paths.append((names.index(name),d,path))
    m9=names.index('METRO 9')
    print('M9 scheduled runs',[(date,sum(l==m9 and k==d for l,k,_ in paths)) for d,date in enumerate(DATES)])
    # Keep the hypothetical M18 separate from observed metro benchmarks.
    for l,calls in trains:
        if names[l]=='METRO 18':
            for d in range(5):paths.append((l,d,[(h,dep//3600%24,f) for h,_,dep,f in calls]))
    departures=co.Counter((d,h,t) for l,d,path in paths for h,t,f in path[:-1] if f&1)
    per_call={(d,h,t):entries[h][d*24+t]/n for (d,h,t),n in departures.items()}
    raw=co.Counter()
    for line,d,path in paths:
        for hub,t,f in path[:-1]:
            if f&1:raw[line,d,band(t)]+=per_call[d,hub,t]
    assigned=sum(entries[h][d*24+t] for d,h,t in departures)
    assert abs(sum(raw.values())-assigned)<.01
    scale,km=factors(raw,names)
    # Fit survival by mode to published passenger-km per journey. Endpoints
    # force all riders off. Stations at which alighting is forbidden retain all.
    # Group identical paths so the fit is independent of departure order.
    groups=[{},{}]
    links={(l,a[0],b[0]):[0.]*240 for l,c in trains for a,b in zip(c,c[1:])}
    samples=co.Counter()
    demand=[]
    for line,d,path in paths:
        mode=int(not names[line].startswith('METRO'))
        legs=[]
        for (h,t,f),(j,_,_) in zip(path,path[1:]):
            board=per_call[d,h,t]*scale[line,d//2,band(t)] if f&1 else 0.
            legs.append(((line,h,j),t,board))
        demand.append((d,mode,legs))
        if d%2==0 and names[line]!='METRO 18':
            key=tuple((leg[0],bool(stop[2]&2)) for leg,stop in zip(legs,path))
            values=groups[mode].setdefault(key,[0.]*len(key))
            for i,(_,_,board) in enumerate(legs):values[i]+=board*(5 if d==0 else 1)
    survive=[]
    for mode,paths_by_type in enumerate(groups):
        # Interstation straight-line distance approximates track length.
        model=[[(board,math.dist(points[a],points[b])*.001,drop)
                for ((l,a,b),drop),board in zip(key,values)] for key,values in paths_by_type.items()]
        trips=sum(n for path in model for n,_,_ in path)
        lo,hi=0.,1.
        for _ in range(32):
            rate=(lo+hi)/2
            passenger_km=0.
            for path in model:
                load=0.
                for n,length,drop in path:
                    load=n+(load*rate if drop else load)
                    passenger_km+=length*load
            if passenger_km/trips<km[mode]:lo=rate
            else:hi=rate
        assert abs(passenger_km/trips-km[mode])<1e-5
        print('Mode',mode,'km per trip',round(passenger_km/trips,3),'retention',round(rate,5))
        survive.append(rate)
    for (d,mode,legs),(_,_,path) in zip(demand,paths):
        load=0.
        for (key,t,board),(_,_,f) in zip(legs,path):
            load=board+(load*survive[mode] if f&2 else load)
            if key not in links:continue
            offset=24*d+t
            samples[key,offset]+=1
            links[key][2*offset]+=load
            links[key][2*offset+1]+=board
    for key,values in links.items():
        for i in range(120):
            n=samples[key,i]
            if n:
                values[2*i]/=n
                values[2*i+1]/=n
    for l,name in enumerate(names):
        total=sum(raw[l,2,b]*scale[l,1,b] for b in range(5))
        print(name,SEATS[name],'seats, Saturday',round(total),'trips, after 20h',round(raw[l,2,4]*scale[l,1,4]))
    names_by_hub={}
    for station in routes[names.index('METRO 9')]['stations']:
        h=min(range(len(points)),key=lambda h:math.dist(points[h],(station['x'],station['z'])))
        names_by_hub[h]=station['name']
    for key,values in links.items():
        if names[key[0]]=='METRO 9' and 'La Muette' in [names_by_hub.get(i) for i in key[1:]]:
            print('M9',*[names_by_hub.get(i) for i in key[1:]],DATES[2],samples[key,68],'trains 20h,',round(values[136],1),'mean riders')
    return links


def build():
    meta,data=profiles()
    points,ids,trains=network()
    routes=json.loads((OUT/'ParisRail.json').read_bytes())['routes']
    entries=[data.get(id,[0]*120) for id in ids]+[[0]*120]*(len(points)-len(ids))
    serving=co.defaultdict(set)
    for line,calls in trains:
        serving[line].update(c[0] for c in calls)
    links=calibrated(points,ids,trains,routes,entries)
    # Central shuttles are clipped at the map edge. Keep the through load
    # from the full timetable, including passengers who boarded off-grid.
    local=[]
    for line,r in enumerate(routes):
        stops=serving[line]
        matched=sum(i<len(ids) and ids[i] in data for i in stops)
        assert matched>0 and (line==16 or matched>=len(stops)*.55)
        print(r['name'],matched,'/',len(stops),'hubs',len(r['runs']),'central patterns')
        for run in r['runs']:
            order=run['indices']
            trip=order+order[-2:0:-1]
            segments=[]
            for a,b in zip(trip,trip[1:]+trip[:1]):
                def closest(i):
                    p=r['stations'][i]
                    return min(stops,key=lambda h:math.dist(points[h],(p['x'],p['z'])))
                src,dst=closest(a),closest(b)
                key=(line,src,dst)
                if key not in links:
                    # One-way loops and skipped stops on the simplified return.
                    key=min((k for k in links if k[0]==line),key=lambda k:
                            math.dist(points[src],points[k[1]])+math.dist(points[dst],points[k[2]]))
                    print('  estimated link',r['stations'][a]['name'],'to',r['stations'][b]['name'])
                segments.append(key)
            local.append((line,segments))
    keys=sorted(links)
    index={key:i for i,key in enumerate(keys)}
    dest=OUT/'ParisEntries.bin'
    with io.BytesIO() as f:
        def write(fmt,*v):f.write(struct.pack('<'+fmt,*v))
        write('IIII',0x50454e32,len(points),len(keys),len(local))
        for tag in ['holidays','vacation']:
            dates=sorted({int(v.replace('-','')) for v in meta[tag]})
            write('I',len(dates))
            write('I'*len(dates),*dates)
        for key in keys:
            write('BHH',*key)
            write('H',SEATS[routes[key[0]]['name']])
            write('240H',*(round(x) for x in links[key]))
        for line,legs in local:
            write('BB',line,len(legs))
            write('H'*len(legs),*(index[k] for k in legs))
        dest.write_bytes(f.getvalue())
    print(len(keys),'directed links',len(local),'local shuttles',dest.stat().st_size,'bytes')


if __name__=='__main__':
    build()
