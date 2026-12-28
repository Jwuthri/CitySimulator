"""Paris regional expansion. Run at project root after paris.py."""
import csv, datetime, io, json, math, zipfile, struct
from collections import Counter, defaultdict
from regions import config, mercator, out, Path, requests

cache=Path("Build/ParisImport")
day="20270108"
def rows(z,name):
    return csv.DictReader(io.TextIOWrapper(z.open(name+'.txt'),encoding='utf-8-sig'))
def on_day(z):
    weekday=datetime.datetime.strptime(day,'%Y%m%d').strftime('%A').lower()
    ok=set()
    if 'calendar.txt' in z.namelist():
        ok={r['service_id'] for r in rows(z,'calendar') if r[weekday]=='1' and r['start_date']<=day<=r['end_date']}
    for r in rows(z,'calendar_dates'):
        if r['date']==day:
            (ok.add if r['exception_type']=='1' else ok.discard)(r['service_id'])
    return ok

def extract():
    name=cache/'idf.zip'
    if not name.exists():
        r=requests.get('https://eu.ftp.opendatasoft.com/stif/GTFS/IDFM-gtfs.zip',timeout=180)
        r.raise_for_status()
        name.write_bytes(r.content)
    z=zipfile.ZipFile(name)
    active=on_day(z)
    ids={f['properties']['idrefligc']:f['properties']['res_com'] for f in json.load(open(cache/'stations.geojson'))['features']}
    codes={r['route_id']:ids[r['route_id'][5:]] for r in rows(z,'routes') if r['route_type'] in ['1','2'] and r['route_short_name']!='TER'}
    trips={t['trip_id']:[codes[t['route_id']],[]] for t in rows(z,'trips') if t['route_id'] in codes and t['service_id'] in active}
    print(len(trips),'services',Counter(t[0] for t in trips.values()),flush=True)
    keys={k.encode():k for k in trips}
    with z.open('stop_times.txt') as f:
        for raw in f:
            k=keys.get(raw.partition(b',')[0])
            if k:
                t=raw.decode().split(',')
                trips[k][1].append((int(t[6]),t[5],t[1],t[2],t[7],t[8]))
    used={p[1] for t in trips.values() for p in t[1]}
    stops={s['stop_id']:[s['stop_name'],s['stop_lon'],s['stop_lat'],s['parent_station']] for s in rows(z,'stops') if s['stop_id'] in used}
    return list(trips.values()),stops

temp=cache/('calls-'+day+'.json')
if not temp.exists():
    temp.write_text(json.dumps(extract(),ensure_ascii=False))
trips,stops=json.loads(temp.read_text())
print(len(trips),len(stops))

# Retain GTFS parent complexes across changes of operator. Several platforms of
# one station may have separate stop IDs and different boarding permissions.
size,cx,cy,_=config(5)
def xy(lon,lat):
    x,y=mercator(float(lat),float(lon))
    return round(4088+(x-cx)*size),round(4088+(cy-y)*size)
def seconds(v):
    h,m,s=map(int,v.split(':'))
    return h*3600+m*60+s
catalogue=json.loads((out/'ParisRail.json').read_text())
routes=[r['name'] for r in catalogue['routes']]+['TER']
stations={}
keys={}
points=defaultdict(list)
def station(key,name,x,z):
    if key not in keys: keys[key]=len(stations)
    i=keys[key]
    if i not in stations: stations[i]=(name,x,z)
    points[i].append((x,z))
    return i
ids={k:station(p or k,name,*xy(x,y)) for k,(name,x,y,p) in sorted(stops.items())}
for i,coords in points.items():
    stations[i]=(stations[i][0],*(round(sum(values)/len(values)) for values in zip(*coords)))
services=[]
def emit(line,calls):
    if len(calls)<2:return
    assert all(0<=a<=b<108000 for _,a,b,_ in calls)
    assert all(x[2]<=y[1] for x,y in zip(calls,calls[1:])),(line,calls)
    services.append((line,calls))
for line,calls in trips:
    emit(routes.index(line),[(ids[k],seconds(a),seconds(b),int(on!='1')+2*int(off!='1')) for _,k,a,b,on,off in sorted(calls)])
# If a railway is present in the station survey before the GTFS feed,
# generate a labelled game service only for the four mapped Line 18 stops.
synthetic=[]
for index,r in enumerate(catalogue['routes']):
    if any(l==index for l,c in services):continue
    assert r['name']=='METRO 18'
    synthetic.append(index)
    chain=[]
    for p in r['stations']:
        near=min(stations,key=lambda i:math.dist(stations[i][1:],(p['x'],p['z'])))
        if math.dist(stations[near][1:],(p['x'],p['z']))>350:
            near=station('M18'+p['name'],p['name'],p['x'],p['z'])
        chain.append(near)
    for d in (chain,chain[::-1]):
        for t in range(19800,90000,480):
            emit(index,[(s,t+j*210,t+j*210+20,3) for j,s in enumerate(d)])

# TER services arriving in Paris must be imported as well as departures.
z=zipfile.ZipFile(cache/'sncf.zip')
active=on_day(z)
codes={t['trip_id'] for t in rows(z,'trips') if t['service_id'] in active}
places={s['stop_id']:s for s in rows(z,'stops') if s['stop_id'].startswith('StopPoint:OCETrain TER-')}
runs=defaultdict(list)
for p in rows(z,'stop_times'):
    if p['trip_id'] in codes and p['stop_id'] in places:
        runs[p['trip_id']].append((int(p['stop_sequence']),p))
anchors={}
halls={d['origin'] for d in catalogue['board']}
ter_halls={}
def terminal(k):
    if k not in anchors:
        p=places[k]
        name=p['stop_name']
        x,y=xy(p['stop_lon'],p['stop_lat'])
        near=min(stations,key=lambda i:math.dist(stations[i][1:],(x,y)))
        if math.dist(stations[near][1:],(x,y))>230 or name in halls:
            near=station('SNCF'+k,name,x,y)
        anchors[k]=near
        if name in halls:ter_halls[near]=name
    return anchors[k]
for run in runs.values():
    calls=[p for _,p in sorted(run)]
    if not any(places[p['stop_id']]['stop_name'] in halls for p in (calls[0],calls[-1])):continue
    emit(routes.index('TER'),[(terminal(p['stop_id']),seconds(p['arrival_time']),seconds(p['departure_time']),
                                int(p['pickup_type']!='1')+2*int(p['drop_off_type']!='1')) for p in calls])
services.sort(key=lambda t:(t[0],t[1][0][2]))
print('TER',len([1 for k,_ in services if k==31]),len(ter_halls))
print('Map',len(stations),len(services),sum(len(v) for k,v in services),min(x for _,x,z in stations.values()),max(x for _,x,z in stations.values()),min(z for _,x,z in stations.values()),max(z for _,x,z in stations.values()))
assert len(ter_halls)==8 and len(routes)==32
with (out/'ParisRegion.bin').open('wb') as file:
    def pack(fmt,*v):file.write(struct.pack('<'+fmt,*v))
    pack('iiii',0x50525331,len(stations),len(services),sum(1<<v for v in synthetic))
    for i,(name,x,z) in stations.items():
        b=name.encode()
        pack('iiHB',x,z,len(b),int(i in ter_halls))
        file.write(b)
    for line,calls in services:
        pack('BH',line,len(calls))
        for c in calls:pack('HiiB',*c)

# Pre-index feasible pairs of trains, including the return trip. Actual
# bookings, capacities, population, employment and fares are handled in Unity.
import random, bisect
rng=random.Random(7438)
by_station=defaultdict(list)
for t,(line,cs) in enumerate(services):
    for i,(s,a,b,flags) in enumerate(cs[:-1]):
        if flags&1:by_station[s].append((b,t,i))
for cs in by_station.values():cs.sort()
def inside(h):
    _,x,z=stations[h]
    return h in ter_halls or 0<=x<=8176 and 0<=z<=8176

def find(h,target,start,latest,route):
    times=by_station[h]
    stop=bisect.bisect_left(times,(latest+1,))
    for idx in range(bisect.bisect_left(times,(start,)),stop):
        dep,t,i=times[idx]
        l,c=services[t]
        if route!=l:continue
        for k in range(i+1,len(c)):
            if c[k][0]==target and c[k][3]&2:return (t,i,k)
    return None

# TER departure halls have distinct platform IDs in SNCF. Allow time to
# cross the concourse to the adjacent IDFM parent complex in both directions.
walk={i:min((j for j in set(ids.values()) if j in by_station),
            key=lambda j:math.dist(stations[i][1:],stations[j][1:])) for i in ter_halls}
assert all(math.dist(stations[i][1:],stations[j][1:])<=230 for i,j in walk.items())

def onward(h,start,first_line):
    if h in walk:
        h=walk[h]
        start+=300
    times=by_station[h]
    for idx in range(bisect.bisect_left(times,(start+300,)),bisect.bisect_left(times,(start+1800,))):
        dep,t,i=times[idx]
        l,c=services[t]
        if l==first_line:continue
        options=[k for k in range(i+1,len(c)) if c[k][3]&2 and inside(c[k][0])]
        if options:return (t,i,rng.choice(options))
    return None

def pair(t,i,j,change):
    line,c=services[t]
    home,start,dep,_=c[i]
    dest,arr,_,_=c[j]
    if home==dest or inside(home) and inside(dest):return
    legs=[(t,i,j)]
    if change and not inside(home):
        connection=onward(dest,arr,line)
        if not connection:return
        legs.append(connection)
        arr=services[connection[0]][1][connection[2]][1]
    # Earlier arrivals suit full shifts. Afternoon travel includes shorter
    # visits, shopping and evening classes. A return must be feasible.
    stay=rng.randint(390,520) if arr<39600 else rng.randint(55,220)
    start=arr+stay*60
    for ride,a,b in reversed(legs[:]):
        l,cs=services[ride]
        reverse=find(cs[b][0],cs[a][0],start,min(96300,start+10800),l)
        if not reverse:return
        legs.append(reverse)
        start=services[reverse[0]][1][reverse[2]][1]+(600 if dest in walk else 300)
    if start-dep>72000:return
    return tuple(legs)

pairs=[]
for t,(line,c) in enumerate(services):
    if c[0][2]>80000:continue
    starts=[i for i in range(len(c)-1) if c[i][3]&1]
    out_starts=[i for i in starts if not inside(c[i][0])]
    outer=[j for j in range(1,len(c)) if c[j][3]&2 and not inside(c[j][0])]
    if not starts or not (out_starts or outer):continue
    found=set()
    for attempt in range(24 if line<17 else 38):
        if len(found)>=(6 if line<17 else 13):break
        i=rng.choice(out_starts if out_starts and attempt%2==0 else starts)
        ends=[j for j in range(i+1,len(c)) if c[j][3]&2 and (not inside(c[i][0]) or not inside(c[j][0]))]
        if not ends:continue
        j=rng.choice(ends)
        result=pair(t,i,j,attempt%4==0)
        if result:found.add(result)
    pairs.extend(sorted(found))
rng.shuffle(pairs)
counts=Counter(services[t][0] for legs in pairs for t,a,b in legs)
print('Feasible pairs',len(pairs),'transfers',sum(len(p)==4 for p in pairs),counts,flush=True)
assert len(counts)==len(routes)
with (out/'ParisRegion.bin').open('ab') as file:
    pack('i',len(pairs))
    for legs in pairs:
        pack('B',len(legs))
        for leg in legs:pack('HBB',*leg)
