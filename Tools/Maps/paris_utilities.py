"""Build the offline Live Paris utility overlay. Run from the project root.
Uses requests, numpy, scipy, shapely and osmium. Raw inputs stay outside Assets.
"""
from datetime import datetime
from pathlib import Path
from collections import defaultdict
import argparse, csv, gzip, json, math, re, struct, tempfile, time, unicodedata
import requests
import numpy as np
from scipy.spatial import cKDTree
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra, connected_components, minimum_spanning_tree

cache = Path('Build/inputs/paris-utilities')
out = Path('Assets/StreamingAssets/Regions/ParisUtilities.bin')
cache.mkdir(parents=True, exist_ok=True)
department = 'code_departement:75'
mwh = 'consommation_annuelle_totale_de_ladresse_mwh'
usage = 'consommation-electrique-par-secteur-dactivite-'
paris = 'code_departement:75 AND annee:2025'
queries = {
    'bt75': ('reseau-souterrain-bt','geometry,code_iris',dict(qs=department)),
    'hta75': ('reseau-souterrain-hta','geometry,code_iris',dict(qs=department)),
    'posts75': ('poste-electrique','geometry,code_iris',dict(qs=department)),
    'homes': ('consommation-annuelle-residentielle-par-adresse','adresse,code_iris,nombre_de_logements,'+mwh,dict(qs=paris)),
    'firms': ('consommation-annuelle-entreprise-par-adresse','adresse,code_iris,'+mwh,dict(qs=paris)),
    'iris': (usage+'iris','code_iris,code_grand_secteur,conso_totale_mwh,nombre_d_habitants',dict(qs=paris)),
}

def fetch(url, target, params=None):
    if target.exists(): return
    for attempt in range(5):
        try:
            with requests.get(url, params=params, timeout=100, stream=True) as response:
                response.raise_for_status()
                tmp = target.with_suffix('.part')
                with tmp.open('wb') as f:
                    for block in response.iter_content(262144): f.write(block)
                tmp.replace(target)
            return
        except requests.RequestException as exc:
            if exc.response is not None and 400 <= exc.response.status_code < 500:
                raise
            if attempt == 4: raise
            time.sleep(3 * (attempt+1))

def request_for(key, size):
    slug, fields, filters = queries[key]
    url = f'https://opendata.enedis.fr/data-fair/api/v1/datasets/{slug}/lines'
    return url, dict(size=size,select=fields,**filters)


def source_folder():
    pointer = cache/'enedis-current.txt'
    if not pointer.exists():
        return cache  # Initial locally preserved edition.
    edition = pointer.read_text().strip()
    if not re.fullmatch(r'enedis-[0-9]+', edition) or not (cache/edition).is_dir():
        raise ValueError('Invalid Enedis edition')
    return cache/edition


def enedis(key, folder=None, *, offline=False):
    folder = folder or source_folder()
    url, params = request_for(key, 10000)
    page = count = 0
    while url:
        path = folder/f'{key}-{page}.json'
        if not offline and (folder==cache or folder.name.startswith('.stage-')):
            fetch(url,path,params)
        data = json.loads(path.read_bytes())
        if page==0:
            total=data['total']
        if not data['results'] or data.get('total',total)!=total or count+len(data['results'])>total:
            raise ValueError(f'Inconsistent Enedis page for {key}')
        yield from data['results']
        count += len(data['results'])
        if count==total:
            break
        url = data.get('next')
        if not url or not url.startswith('https://opendata.enedis.fr/data-fair/api/v1/datasets/'):
            raise ValueError('Incomplete Enedis download')
        params = None
        page += 1
    print(key,count,flush=True)


def check_sources():
    failures = []
    for key in queries:
        try:
            url, params = request_for(key, 1)
            response = requests.get(url, params=params, timeout=(6,20))
            response.raise_for_status()
            data = response.json()
            if not data['results'] or not data['total']:
                raise ValueError('Empty result')
            print('Enedis live source',key,data['total'])
        except (requests.RequestException,ValueError,KeyError,TypeError) as exc:
            failures.append(key)
            print(key,'source unavailable',type(exc).__name__,getattr(getattr(exc,'response',None),'status_code',''))
    return failures


def validate_export(key, folder, *, offline=False):
    """Check the columns and types actually consumed by the utility model."""
    missing=set(queries[key][1].split(','))
    numeric=set((mwh,'nombre_de_logements','conso_totale_mwh','nombre_d_habitants')) & missing
    count=0
    for row in enedis(key,folder,offline=offline):
        if not isinstance(row,dict):
            raise ValueError(f'Invalid Enedis record for {key}')
        missing.difference_update([field for field in missing if row.get(field) is not None])
        if key in ('bt75','hta75','posts75'):
            geo=json.loads(row['geometry'])
            kind='Point' if key=='posts75' else 'LineString'
            points=[geo['coordinates']] if kind=='Point' else geo['coordinates']
            if (geo['type']!=kind or (kind=='LineString' and len(points)<2)
                    or any(len(p)!=2 or not (-180<=p[0]<=180 and -90<=p[1]<=90) for p in points)):
                raise ValueError(f'Invalid Enedis geometry for {key}')
        else:
            if not isinstance(row.get('code_iris'),str) or (key=='iris' and not row.get('code_grand_secteur')):
                raise ValueError(f'Missing Enedis census code for {key}')
            for field in numeric:
                value=row.get(field)
                if value is not None and (not isinstance(value,(int,float)) or not math.isfinite(value)):
                    raise ValueError(f'Invalid Enedis number for {key}')
        count+=1
    if missing:
        raise ValueError(f'Missing columns for {key}: {sorted(missing)}')
    return count


def refresh_enedis():
    # Keep the six linked exports together, including the same reporting year.
    # This step stages source data only. Rebuilding the shipped file is separate.
    failures=check_sources()
    if failures:
        raise SystemExit('Retaining the prior Enedis edition. Failed: '+', '.join(failures))
    with tempfile.TemporaryDirectory(dir=cache,prefix='.stage-') as temp:
        folder = Path(temp)
        prior = source_folder()
        for key in queries:
            count = validate_export(key,folder)
            first = prior/f'{key}-0.json'
            if first.exists() and count < .8*json.loads(first.read_bytes())['total']:
                raise ValueError(f'Unexpected drop in {key} coverage')
        name='enedis-'+str(time.time_ns())
        folder.rename(cache/name)
        pointer=cache/'enedis-current.txt'
        tmp=pointer.with_suffix('.part')
        tmp.write_text(name)
        tmp.replace(pointer)
        print('Validated active source edition',name)


def streets():
    import osmium
    path = cache/'streets.jsonl'
    if not path.exists():
        pbf = cache/'idf.osm.pbf'
        fetch('https://download.geofabrik.de/europe/france/ile-de-france/ile-de-france-261230.osm.pbf',pbf)
        roads = 'primary secondary tertiary residential living_street unclassified pedestrian'.split()
        tags = [('highway',key) for key in roads]+[('power','substation'),('man_made','reservoir_covered'),('man_made','pipeline')]
        with path.with_suffix('.tmp').open('w') as f:
            for obj in osmium.FileProcessor(pbf).with_locations().with_filter(osmium.filter.TagFilter(*tags)):
                if obj.is_relation(): continue
                if obj.is_node():
                    pts = [(obj.location.lon,obj.location.lat)]
                else:
                    if not obj.nodes or not obj.nodes[0].location.valid(): continue
                    n = obj.nodes[0]
                    if not (2.18<n.lon<2.49 and 48.75<n.lat<48.93): continue
                    pts = [(n.lon,n.lat) for n in obj.nodes if n.location.valid()]
                if not pts or not (2.18<pts[0][0]<2.49 and 48.75<pts[0][1]<48.93): continue
                print(json.dumps((dict(obj.tags),pts),ensure_ascii=False),file=f)
        path.with_suffix('.tmp').replace(path)
    with path.open() as f:
        for line in f: yield json.loads(line)

# Same spherical Mercator tangent scale and origin as ParisGeo.World.
def world(points):
    lon,lat = np.radians(np.array(points)).T
    base = math.radians(48.859)
    return 4088+6378137*math.cos(base)*np.column_stack((
        lon-math.radians(2.326), np.arcsinh(np.tan(lat))-math.asinh(math.tan(base))))

def normalize(address):
    ascii_name = unicodedata.normalize('NFKD',address.upper()).encode('ascii','ignore').decode()
    return re.sub('[^A-Z0-9]','',ascii_name)

def demand():
    ban = cache/'adresses-75.csv.gz'
    fetch('https://adresse.data.gouv.fr/data/ban/adresses/latest/csv/adresses-75.csv.gz',ban)
    coords = []
    lookup = defaultdict(set)
    districts = defaultdict(list)
    with gzip.open(ban,'rt') as f:
        for row in csv.DictReader(f,delimiter=';'):
            i = len(coords)
            coords.append((float(row['lon']),float(row['lat'])))
            district = row['code_insee']
            districts[district].append(i)
            for street in ('nom_voie','nom_afnor'):
                if row[street]:
                    key = normalize(row['numero']+row['rep']+row[street])
                    lookup[district,key].add(i)
    xy = world(coords)
    matched = np.zeros((2,len(xy)))
    homes = np.zeros(len(xy))
    zones = np.full(len(xy),'',dtype='U9')
    for sector,key in enumerate(('homes','firms')):
        count = 0
        for a in enedis(key):
            iris = a['code_iris']
            ids = lookup[iris[:5],normalize(a.get('adresse') or '')]
            if len(ids)!=1 or not iris.isnumeric() or not a.get(mwh): continue
            i = next(iter(ids))
            if zones[i] and zones[i]!=iris: continue
            zones[i] = iris
            matched[sector,i] += a[mwh]
            homes[i] += a.get('nombre_de_logements') or 0
            count += 1
        print('matched',count)
    # Estimate neighbourhood membership for unreported addresses within
    # each arrondissement. Retain the actual neighbourhood totals.
    for district,ids in districts.items():
        local = np.array(ids)
        known = local[zones[local]!='']
        if len(known):
            zones[local] = zones[known[cKDTree(xy[known]).query(xy[local])[1]]]
    totals = defaultdict(lambda:np.zeros(2))
    population = defaultdict(float)
    for row in enedis('iris'):
        code = row['code_iris']
        totals[code][int(row['code_grand_secteur']!='RESIDENTIEL')] += row.get('conso_totale_mwh') or 0
        population[code] = max(population[code],row.get('nombre_d_habitants') or 0)
    by_zone = defaultdict(list)
    for i,code in enumerate(zones): by_zone[code].append(i)
    loads = np.zeros_like(matched)
    residents = np.zeros(len(xy))
    for code,total in totals.items():
        ids = np.array(by_zone[code] or districts[code[:5]])
        assert len(ids)
        # Masked/ungeocoded zones only add their residual, never count an
        # address twice. Bound the sum even when datasets disagree by sector.
        for s,amount in enumerate(total):
            values = matched[s,ids] if by_zone[code] else np.zeros(len(ids))
            actual = values.sum()
            residual = values==0
            if not residual.any(): residual[:] = True
            loads[s,ids] += values*min(1,amount/max(actual,1e-9))+residual*(max(0,amount-actual)/residual.sum())
        weights = np.maximum(homes[ids],1)
        residents[ids] += population[code]*weights/weights.sum()
    assert np.allclose(loads.sum(axis=1),sum(totals.values()))
    assert np.isclose(residents.sum(),sum(population.values()))
    # Apur / Eau de Paris 2024, consumed volume. Approximate household
    # share by residents and other uses by local non-household activity.
    litres = 150800000*1000/(366*86400)
    water = litres*(.75*residents/residents.sum()+.25*loads[1]/loads[1].sum())
    assert np.isclose(water.sum(),litres)
    print('citywide MWh, residents, L/s',loads.sum(),residents.sum(),litres)
    return xy, loads.sum(axis=0)*1000/8760, water

# Segment kinds match ParisUtilities.cs. Only OSM and operator-documented
# water alignments are solid. Inferred connectors stay a separate kind.
LV,MV,JOIN,PIPE,RING,AQUEDUCT = range(6)

class Network:
    def __init__(self):
        self.ids,self.edges = {},{}
    def path(self,points,kind,cost=1):
        last = None
        for pt in points:
            key = (round(float(pt[0]),1),round(float(pt[1]),1))
            i = self.ids.setdefault(key,len(self.ids))
            if last is not None and last!=i:
                edge = min(i,last),max(i,last)
                self.edges[edge] = min(self.edges.get(edge,(math.inf,0)),(cost,kind))
            last = i

    def inner_main(self):
        # Model one corridor between Place de Clichy and Rue de
        # Ménilmontant. The OSM boulevards have separate carriageways.
        xy = np.array(list(self.ids))
        u,v = np.array(list(self.edges)).T
        kind = np.array([k for cost,k in self.edges.values()])
        length = np.linalg.norm(xy[u]-xy[v],axis=1)
        graph = csr_matrix((length*np.where(kind==RING,.1,1),(u,v)),shape=(len(xy),len(xy)))
        start,end = cKDTree(xy).query(world([(2.327493,48.883669),(2.383286,48.867107)]))[1]
        _,parent = dijkstra(graph,directed=False,indices=start,return_predecessors=True)
        route = set()
        while end!=start:
            last = parent[end]
            assert last>=0
            route.add((min(end,last),max(end,last)))
            end = last
        for edge,(_,k) in self.edges.items():
            if k==RING and edge not in route: self.edges[edge] = (.72,PIPE)
        mapped = sum(np.linalg.norm(xy[a]-xy[b]) for (a,b),(_,k) in self.edges.items() if k==RING)
        print('inner main corridor metres',mapped)
        assert 4800<mapped<6000

    def bridge(self,xy,u,v):
        # Adjacent cable records often stop at opposite walls of the
        # same cabinet. Join nearby dangling ends only between fragments.
        # Use a spanning forest to avoid inventing loops or short circuits.
        n = len(xy)
        count,group = connected_components(csr_matrix((np.ones(len(u)),(u,v)),shape=(n,n)),directed=False)
        tips = np.where(np.bincount(np.r_[u,v])==1)[0]
        pairs = cKDTree(xy[tips]).query_pairs(8,output_type='ndarray')
        a,b = tips[pairs.T]
        ok = group[a]!=group[b]
        a,b = a[ok],b[ok]
        if not len(a): return
        x,y = group[a],group[b]
        dist = np.linalg.norm(xy[a]-xy[b],axis=1)
        order = np.lexsort((dist,x,y))
        first = order[np.r_[True,(np.diff(x[order])!=0)|(np.diff(y[order])!=0)]]
        links = csr_matrix((dist[first],(x[first],y[first])),shape=(count,count))
        tree = minimum_spanning_tree(links)
        lookup = {(x[i],y[i]):i for i in first}
        for key in zip(*tree.nonzero()):
            i = lookup[key]
            self.edges[a[i],b[i]] = (1,JOIN)

    def route(self,sites,demands,loads,water=False):
        xy = np.array(list(self.ids))
        n = len(xy)
        u,v = np.array(list(self.edges)).T
        if not water:
            self.bridge(xy,u,v)
            u,v = np.array(list(self.edges)).T
        weight,_ = np.array(list(self.edges.values())).T
        costs = np.linalg.norm(xy[u]-xy[v],axis=1)*weight
        def graph():
            return csr_matrix((costs,(u,v)),shape=(n,n))
        _,component = connected_components(graph(),directed=False)
        valid = np.arange(n)
        if water: valid = valid[component==np.bincount(component).argmax()]
        tree = cKDTree(xy[valid])
        roots = valid[tree.query(sites)[1]]
        locations = valid[tree.query(demands)[1]]
        supply = dict(zip(roots,range(len(sites))))
        if water:
            # Adjust access costs for distant reservoirs. Without offsets
            # the closest inner reservoir takes almost all central demand.
            offsets = np.array([3450,2600,3000,0,0])
            costs = np.r_[costs,offsets+.01]
            u,v = np.r_[u,roots],np.r_[v,np.full(len(roots),n)]
            n += 1
            dist,parent = dijkstra(graph(),directed=False,indices=n-1,return_predecessors=True)
            dist,parent = dist[:-1],parent[:-1]
            parent[roots] = -1
        else:
            # A geometric fragment with no substation can still carry
            # demand. Feed it from its nearest transformer/source, showing
            # only short estimated gaps. Never label these as Enedis lines.
            mask = ~np.isin(component,component[roots])
            orphan = valid[mask]
            if len(orphan):
                gap,near = cKDTree(sites).query(xy[orphan])
                chosen = np.lexsort((gap,component[orphan]))
                first = chosen[np.r_[True,np.diff(component[orphan[chosen]])!=0]]
                supply.update(zip(orphan[first],near[first]))
            dist,parent,_ = dijkstra(graph(),directed=False,indices=list(supply),min_only=True,return_predecessors=True)
        assert np.isfinite(dist[locations]).all()
        through = np.bincount(locations,weights=loads,minlength=len(xy))
        source = np.zeros(len(sites))
        order = np.argsort(dist)
        for i in order[::-1]:
            if parent[i]>=0: through[parent[i]] += through[i]
            elif through[i]>0: source[supply[i]] += through[i]
        assert np.isclose(source.sum(),loads.sum())
        print('network',len(xy),'links',len(self.edges),'supply',len(supply),'total',source.sum(),'max',source.max())
        # Chainage for downstream arrows is geometric distance. Weighted
        # shortest-path costs would make the arrows jump at intersections.
        metres = np.zeros(len(xy))
        if water:
            lengths = np.linalg.norm(xy-xy[np.maximum(0,parent)],axis=1)
            for i in order:
                if parent[i]>=0: metres[i] = metres[parent[i]]+lengths[i]
        else: metres = dist
        lines = []
        for (a,b),(_,k) in self.edges.items():
            if dist[a]>dist[b]: a,b=b,a
            flow = through[b] if parent[b]==a else 0
            if not flow and k in (JOIN,PIPE): continue
            lines.append((k,*xy[a],*xy[b],flow,metres[a]))
        for i,site in supply.items():
            gap = np.linalg.norm(xy[i]-sites[site])
            if through[i]>0 and .1<gap<=(500 if water else 45):
                lines.append((PIPE if water else JOIN,*sites[site],*xy[i],through[i],metres[i]-gap))
        return lines,source

def cables(key,kind):
    import shapely
    net = Network()
    for item in enedis(key):
        geo = json.loads(item['geometry'])
        assert geo['type']=='LineString'
        points = world(geo['coordinates'])
        if len(points)>2: points = np.asarray(shapely.LineString(points).simplify(.25).coords)
        net.path(points,kind)
    return net

def infrastructure(xy):
    paris_points = cKDTree(xy)
    pipes = Network()
    aqueducts,sources = [],[]
    names = ['Montsouris','Ménilmontant','Les Lilas','Saint-Cloud','L’Haÿ-les-Roses']
    reservoirs = {}
    ring = {'Boulevard de Clichy','Boulevard Marguerite de Rochechouart',
            'Boulevard de la Chapelle','Boulevard de la Villette','Boulevard de Belleville'}
    for tags,pts in streets():
        name = tags.get('name','')
        road = tags.get('highway')
        if road and len(pts)>1:
            # Eau de Paris describes the 800 mm northern inner main by
            # street, not by pipe survey. Use the boulevards as corridors.
            main = name in ring or (name=='Boulevard Barbès' and pts[0][1]<48.884)
            cost = .32 if main else .72 if road in ('primary','secondary','tertiary') else 1
            pipes.path(world(pts),RING if main else PIPE,cost)
        elif tags.get('man_made')=='pipeline' and tags.get('substance')=='water' and (
                tags.get('operator')=='Eau de Paris' or name=="Aqueduc de l'Avre"):
            # Supply aqueducts are context only. Consumer withdrawals
            # cannot be equated with the raw water entering Paris.
            points = world(pts)
            for a,b in zip(points,points[1:]): aqueducts.append((AQUEDUCT,*a,*b,0,0))
        elif tags.get('man_made')=='reservoir_covered':
            for i,key in enumerate(['de Montsouris','de Ménilmontant','des Lilas',"des Eaux de l'Avre",'de l’Haÿ-les-Roses']):
                if name.endswith(key): reservoirs[i] = world(pts).mean(axis=0)
        elif tags.get('power')=='substation' and re.search(r'^(225000|63000);20000',tags.get('voltage','')):
            pt = world(pts).mean(axis=0)
            if paris_points.query(pt)[0]>550 or "RER" in name: continue
            label = re.sub(r"^Poste (électrique|source) (des |du |de |d')?",'',name)
            sources.append((label or 'Substation',pt))
    assert len(reservoirs)==5 and len(sources)>10
    pipes.inner_main()
    return pipes,aqueducts,[(name,reservoirs[i]) for i,name in enumerate(names)],sources

def build():
    xy,power,water = demand()
    pipes,aqua,reservoirs,stations = infrastructure(xy)
    lines,water_out = pipes.route([p for _,p in reservoirs],xy,water,True)
    lines.extend(aqua)
    del pipes
    print('reservoir L/s',water_out)
    assert min(water_out)>0
    posts = world([json.loads(a['geometry'])['coordinates'] for a in enedis('posts75')])
    low,transformers = cables('bt75',LV).route(posts,xy,power)
    medium,grid = cables('hta75',MV).route([p for _,p in stations],posts,transformers)
    assert np.isclose(grid.sum(),power.sum())
    sites = [(0,*p,q,name) for (name,p),q in zip(reservoirs,water_out)]
    sites += [(1,*p,q,name) for (name,p),q in zip(stations,grid)]
    sites += [(2,*p,q,'') for p,q in zip(posts,transformers)]
    # RTE and Enedis have different coverage. Scale by the regional
    # RTE reading relative to its OWN 2025 mean, never by the Paris total.
    path = cache/'rte-year.json'
    fetch('https://odre.opendatasoft.com/api/explore/v2.1/catalog/datasets/eco2mix-regional-cons-def/exports/json',path,
          dict(select='date_heure,consommation',timezone='Europe/Paris',
               where="code_insee_region='11' AND date_heure >= date'2025-01-01' AND date_heure < date'2026-01-01'"))
    samples = [[] for _ in range(48)]
    for row in json.loads(path.read_bytes()):
        t = datetime.fromisoformat(row['date_heure'])
        if row['consommation'] is not None:
            samples[t.hour*2+t.minute//30].append(row['consommation'])
    assert min(map(len,samples))>=360
    baseline = np.mean([mw for slot in samples for mw in slot])
    profile = np.array([np.mean(slot) for slot in samples])
    profile /= profile.mean()
    print('RTE regional MW',baseline,'profile range',profile.min(),profile.max())
    lines += medium+low
    temp=out.with_suffix('.part')
    with temp.open('wb') as raw,gzip.GzipFile(filename='',fileobj=raw,mode='wb',mtime=0,compresslevel=6) as f:
        f.write(struct.pack('<4sfffii',b'PU02',water.sum(),grid.sum(),baseline,len(sites),len(lines)))
        f.write(struct.pack('<48f',*profile))
        for kind,x,y,load,name in sites:
            label = name.encode()
            f.write(struct.pack('<BfffB',kind,x,y,load,len(label))+label)
        # High loads last so that major branches draw above local stubs.
        for segment in sorted(lines,key=lambda s:s[5]):
            f.write(struct.pack('<Bffffff',*segment))
    temp.replace(out)
    print(len(lines),'segments',len(sites),'sites',out.stat().st_size,'bytes')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    mode=parser.add_mutually_exclusive_group()
    mode.add_argument('--check-enedis',action='store_true',help='Check all six live queries and verify cached totals without publishing')
    mode.add_argument('--refresh-enedis',action='store_true',help='Activate all six fresh source files together after validation')
    args=parser.parse_args()
    if args.check_enedis:
        failures=check_sources()
        for key in queries:
            validate_export(key,source_folder(),offline=True)
        if failures:
            raise SystemExit('Enedis cached pages verified. Live sources failed: '+', '.join(failures))
    elif args.refresh_enedis:
        refresh_enedis()
    else:
        build()
