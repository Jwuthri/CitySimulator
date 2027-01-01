"""Project IDFM Q2 2026 validations onto Tidehaven's Paris service patterns.

Run after live_footfall.py and regional.py using the same cached snapshots.
No validation contains a destination. Divide each station's hourly entries among
actual eligible departures, then propagate an estimated surviving load over
the ordered calls. Emit proportions to scale to the game's smaller trains.
"""
import collections as co
import datetime as dt
import json
import math
import struct
from pathlib import Path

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


def build():
    meta,data=profiles()
    points,ids,trains=network()
    routes=json.loads((OUT/'ParisRail.json').read_bytes())['routes']
    entries=[data.get(id,[0]*120) for id in ids]+[[0]*120]*(len(points)-len(ids))
    serving=co.defaultdict(set)
    departures=co.Counter()
    for line,calls in trains:
        for j,(hub,arr,dep,flags) in enumerate(calls):
            serving[line].add(hub)
            if j+1<len(calls) and flags&1:departures[hub,dep//3600%24]+=1
    # Each eligible tap is apportioned once across lines, branches and
    # directions. No boarding rate is inferred during a service gap.
    per_train={}
    for (hub,hour),n in departures.items():
        per_train[hub,hour]=[entries[hub][24*d+hour]/n for d in range(5)]
    for d in range(5):
        assigned=sum(per_train[k][d]*n for k,n in departures.items())
        observed=sum(entries[h][24*d+t] for h,t in departures)
        assert abs(assigned-observed)<.001
        print(TYPES[d],round(observed),'entries in hours with departures')
    # Reference capacities and mean ride lengths are model assumptions.
    # Scale the resulting fill fraction to each virtual train's own seats.
    links=co.defaultdict(lambda:[0.]*240)
    samples=co.Counter()
    for line,calls in trains:
        capacity=700 if line<17 else 1500
        retention=6/7 if line<17 else 4/5
        loads=[0.]*5
        for j,(hub,arr,dep,flags) in enumerate(calls[:-1]):
            hour=dep//3600%24
            key=line,hub,calls[j+1][0]
            samples[key,hour]+=1
            totals=links[key]
            for d in range(5):
                board=per_train[hub,hour][d] if flags&1 else 0
                if flags&2:loads[d]*=retention
                loads[d]+=board
                i=2*(24*d+hour)
                totals[i]+=min(1,loads[d]/capacity)
                totals[i+1]+=min(1,board/capacity)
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
    with dest.open('wb') as f:
        def write(fmt,*v):f.write(struct.pack('<'+fmt,*v))
        write('IIII',0x50454e31,len(points),len(keys),len(local))
        for tag in ['holidays','vacation']:
            dates=sorted({int(v.replace('-','')) for v in meta[tag]})
            write('I',len(dates))
            write('I'*len(dates),*dates)
        for key in keys:
            write('BHH',*key)
            values=links[key]
            f.write(bytes(round(255*x/max(1,samples[key,i//2%24])) for i,x in enumerate(values)))
        for line,legs in local:
            write('BB',line,len(legs))
            write('H'*len(legs),*(index[k] for k in legs))
    print(len(keys),'directed links',len(local),'local shuttles',dest.stat().st_size,'bytes')


if __name__=='__main__':
    build()
