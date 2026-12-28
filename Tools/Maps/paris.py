"""Compile offline Île-de-France lines for the mapped Paris terrain. Run from project root."""
import csv, io, json, math, zipfile, datetime
from collections import defaultdict, Counter
import networkx as nx
from regions import config, mercator, out, Path, requests

cache = Path("Build/ParisImport")
cache.mkdir(exist_ok=True, parents=True)
size, cx, cz, _ = config(5)

def local(lon, lat):
    x, z = mercator(float(lat), float(lon))
    return round(4088+(x-cx)*size), round(4088+(cz-z)*size)

def source(name, url):
    path = cache/name
    if not path.exists():
        response = requests.get(url, timeout=180)
        response.raise_for_status()
        path.write_bytes(response.content)
    return path

def features(name, dataset):
    path = source(name+'.geojson', 'https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/'+dataset+'/exports/geojson')
    for item in json.loads(path.read_text())['features']:
        p = item['properties']
        yield p['res_com'], p, item['geometry']['coordinates']

stops, tracks, colours = defaultdict(dict), defaultdict(list), {}
for key, p, ll in features('stations','emplacement-des-gares-idf'):
    if key.startswith(('METRO ', 'RER ', 'TRAIN ', 'TER ')):
        stops[key][local(*ll)] = p['nom_gares']
for key, p, coords in features('traces-du-reseau-ferre-idf','traces-du-reseau-ferre-idf'):
    if key in stops:
        tracks[key].append([local(*pt) for pt in coords])
        colours[key] = int(p['colourweb_hexa'] or '56bad2', 16)

def key_order(key):
    kind, code = key.split()
    return ['METRO','RER','TRAIN','TER'].index(kind), code.replace('bis','.5').zfill(4) if kind!='METRO' else float(code.replace('bis','.5'))

def route(key):
    nodes = list(stops[key])
    graph = nx.Graph()
    graph.add_nodes_from(range(len(nodes)))
    def near(pt):
        return min(graph, key=lambda i:math.dist(pt,nodes[i]))
    for line in tracks[key]:
        a,b = near(line[0]),near(line[-1])
        if a!=b:
            graph.add_edge(a,b,weight=math.dist(nodes[a],nodes[b]),geometry=line,start=a)
    # Use longest station chains for two-way trains. Remaining branches run
    # from the junction to their terminus. No wraparound at the map edge.
    def chains(g):
        g=g.copy()
        while g.number_of_edges():
            _,path=max((ds[v],ps[v]) for u,(ds,ps) in nx.all_pairs_dijkstra(g) for v in ds)
            yield path
            g.remove_edges_from(zip(path,path[1:]))
    order=list(dict.fromkeys(i for path in chains(graph) for i in path))
    order.extend(i for i in graph if i not in order)
    inside=[i for i,(x,z) in enumerate(nodes) if 0<=x<=8176 and 0<=z<=8176]
    runs=[]
    if not key.startswith('TER'):
        covered=set()
        for path in chains(graph.subgraph(inside)):
            if set(path)<=covered: continue
            covered.update(path)
            segments=[]
            for a,b in zip(path,path[1:]):
                edge=graph[a][b]
                coords=edge['geometry']
                if edge['start']!=a: coords=coords[::-1]
                # Some branches begin at a track junction instead of a platform.
                # Include the common approach before the split (Champ de Mars).
                if math.dist(nodes[a],coords[0])>100:
                    for approach in tracks[key]:
                        if coords[0]==approach[0]: approach=approach[::-1]
                        if coords[0]==approach[-1] and math.dist(nodes[a],approach[0])<50:
                            coords=approach[:-1]+coords
                            break
                assert max(math.dist(nodes[a],coords[0]),math.dist(nodes[b],coords[-1]))<100, (key,a,b)
                # Encode projected coordinates in travel order. Unity JSON
                # supports a flat array on each segment.
                segments.append(dict(xz=[v for point in coords for v in point]))
            runs.append(dict(indices=[order.index(i) for i in path],segments=segments))
        print(key,len(inside),[len(p['indices']) for p in runs], [stops[key][nodes[i]] for i in set(inside)-covered])
    return dict(name=key, colour=colours[key], runs=runs,
                stations=[dict(name=stops[key][nodes[i]],x=nodes[i][0],z=nodes[i][1]) for i in order])

def departures():
    archive=zipfile.ZipFile(source('sncf.zip','https://eu.ftp.opendatasoft.com/sncf/plandata/Export_OpenData_SNCF_GTFS_NewTripId.zip'))
    def table(name):
        return csv.DictReader(io.TextIOWrapper(archive.open(name+'.txt'), encoding='utf-8-sig'))
    locations={s['stop_id']:s for s in table('stops') if s['stop_id'].startswith('StopPoint:OCETrain TER-')}
    starts,ends={},{}
    for t in table('stop_times'):
        sid=t['stop_id']
        if sid not in locations: continue
        trip=t['trip_id']
        if t['stop_sequence']=='0' and locations[sid]['stop_name'].startswith('Paris ') and t['pickup_type']!='1':
            starts[trip]=(sid,t['departure_time'])
        if trip in starts: ends[trip]=sid
    services={t['trip_id']:t['service_id'] for t in table('trips') if t['trip_id'] in starts}
    days=defaultdict(set)
    for d in table('calendar_dates'):
        if d['exception_type']=='1': days[d['date']].add(d['service_id'])
    counts=Counter(services.values())
    day=max((d for d in sorted(days) if datetime.datetime.strptime(d,'%Y%m%d').weekday()<5),key=lambda d:sum(counts[s] for s in days[d]))
    board=[]
    for trip,(sid,time) in starts.items():
        if services[trip] not in days[day] or ends[trip]==sid: continue
        s=locations[sid]
        x,z=local(s['stop_lon'],s['stop_lat'])
        board.append(dict(origin=s['stop_name'],destination=locations[ends[trip]]['stop_name'],minute=(int(time[:2])*60+int(time[3:5]))%1440,x=x,z=z))
    print(day,Counter(d['origin'] for d in board))
    return datetime.datetime.strptime(day,'%Y%m%d').strftime('%d %b %Y'),sorted(board,key=lambda d:(d['origin'],d['minute']))

routes=[route(k) for k in sorted(stops,key=key_order) if not k.startswith('TER ')]
day,board=departures()
assert board and max(len(run['indices']) for r in routes for run in r['runs'])<=27
assert sum(len(r['runs']) for r in routes)<=24
print('Runs',sum(len(r['runs']) for r in routes))
(out/'ParisRail.json').write_text(json.dumps(dict(routes=routes,date=day,board=board),ensure_ascii=False,separators=(',',':')))
