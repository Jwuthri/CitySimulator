"""Offline calibration for playable Paris. No match observations in the player file.
uv run --with shapely python Tools/Maps/paris_mobility.py [--fetch]
"""
import collections as co
import csv,datetime as dt,io,json,math,statistics as st,sys,zipfile
from urllib.parse import urlencode
from urllib.request import urlopen
from shapely.geometry import Point,shape
from shapely import STRtree
from paris_connections import CACHE,compile_connections
from paris_ridership import INPUT,OUT,TYPES,network
MATCH='2026-05-02'
# Pairs are other April Paris home games and same-weekday controls.
TRAIN={8:[1,15],19:[5,26],28:[7,14,21]}
# Other Saturdays on a long weekend. May 9 follows a Friday holiday,
# May 16 follows Ascension and April 4 is the Easter weekend.
BRIDGE=('2026-04-04','2026-05-09','2026-05-16')
ROAD_DAYS=(1,4,5,7,8,11,14,15,18,19,21,25,26,28,39,46)
IDF='https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/'
CITY='https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/'
DEPTS=(77,78,91,92,93,94,95)
def fetch():
    CACHE.mkdir(parents=True,exist_ok=True)
    def get(name,url,**p):
        with urlopen(url+('?'+urlencode(p) if p else ''),timeout=180) as f:data=f.read()
        if name!='commute':json.loads(data)
        (CACHE/(name+'.raw')).write_bytes(data)
    get('commute','https://www.insee.fr/fr/statistiques/fichier/8582949/base-flux-mobilite-domicile-lieu-travail-2022_csv.zip')
    get('arr',CITY+'arrondissements/exports/geojson')
    for i in DEPTS:get(str(i),f'https://geo.api.gouv.fr/departements/{i}/communes',format='geojson',geometry='contour')
    get('groups',IDF+'referentiel-des-lignes/exports/json',select='id_line,id_groupoflines,shortname_line,transportmode')
    get('sd',IDF+'validations-reseau-surface-nombre-validations-par-jour-2eme-trimestre/exports/json',select='id_groupoflines,libelle_ligne,jour,sum(nb_vald) as n',group_by='id_groupoflines,libelle_ligne,jour')
    get('sh',IDF+'validation-reseau-surface-profils-horaires-par-jour-type-2eme-trimestre/exports/json',select='id_groupofligne,libelle_ligne,cat_jour,trnc_horr_60,pourcentage_validations')
    get('m04',CITY+'comptage-multimodal-comptages/exports/json',where="t>=date'2026-04-01' and t<date'2026-05-01'",select='mode,t,sum(nb_usagers) as volume,count(*) as n',group_by='mode,t',timezone='Europe/Paris')
    for d in sorted({n+i for n in (*ROAD_DAYS,32) for i in (0,1)}):
        day=dt.date(2026,4,1)+dt.timedelta(days=d-1)
        get(str(day),CITY+'comptages-routiers-permanents/exports/json',where=f"within_distance(geo_point_2d,geom'POINT(2.272 48.8467)',1200m) and t_1h >=date'{day}' and t_1h <date'{day+dt.timedelta(days=1)}'",select='iu_ac,libelle,geo_point_2d,t_1h,q,k,etat_barre',timezone='Europe/Paris')
    compile_connections()
def read(k):return json.loads((CACHE/(str(k)+'.raw')).read_bytes())
def pos(x,y):
    return (round(4088+(x-2.326)*73240),round(4088+(y-48.859)*111319.49))
def commute(points):
    codes=[];polys=[]
    for k in ('arr',*DEPTS):
        for f in read(k)['features']:
            polys.append(shape(f['geometry']))
            codes.append(str(f['properties']['c_arinsee' if k=='arr' else 'code']))
    tree=STRtree(polys)
    zone=[]
    for x,y in points:
        p=Point(2.326+(x-4088)/73240,48.859+(y-4088)/111319.49)
        j=tree.nearest(p)
        zone.append(int(codes[j]) if p.distance(polys[j])<.001 else 0)
    present=set(zone)
    flows=[]
    with zipfile.ZipFile(CACHE/'commute.raw') as z:
        for a,_,b,_,n in csv.reader(io.TextIOWrapper(z.open(z.namelist()[0])),delimiter=';'):
            if a.isdigit() and b.isdigit() and int(a) in present and int(b) in present:
                flows.extend((int(a),int(b),max(1,round(float(n)))))
    print('commute zones',len(present)-1,'flows',len(flows)//3)
    return zone,flows

def daily(raw):
    groups=co.defaultdict(list)
    for date,v in raw.items():
        if date>=MATCH or date in ('2026-04-03','2026-04-20','2026-04-22','2026-05-01') or int(date[-2:]) in TRAIN:continue
        groups[cat(date)].append(v)
    def value(i):
        return round(st.median(groups[i] or groups[i^1] or groups[0] or list(sum(groups.values(),[])) or [0]))
    days=[value(i) for i in range(5)]
    delta=[]
    for a,controls in TRAIN.items():
        def get(n):return raw.get('2026-04-%02d'%n)
        base=[get(n) for n in controls if get(n)!=None]
        if get(a)!=None and base:delta.append(get(a)-st.median(base))
    return days,max(0,round(st.median(delta or [0])))

def cat(date):
    dt0=dt.date.fromisoformat(date)
    if dt0.weekday()==6 or date in meta['holidays']:return 4
    return (2 if dt0.weekday()==5 else 0)+int(date in meta['vacation'])

def hourly(days,profiles):
    result=[]
    for d,n in enumerate(days):
        h=profiles.get(d) or profiles.get(0) or [1]*24
        result.extend(round(n*x/(sum(h) or 1),3) for x in h)
    return result

def gates(ids):
    totals=co.defaultdict(dict);profiles=co.defaultdict(lambda:co.defaultdict(lambda:[0]*24))
    for r in json.loads((INPUT/'daily.json').read_bytes()):
        totals[r['id_zdc']][r['jour'][:10]]=r['entries']
    for r in json.loads((INPUT/'hourly.json').read_bytes()):
        h=r['trnc_horr_60']
        if h and 'H' in h and r['cat_jour'] in TYPES:
            profiles[r['id_zdc']][TYPES.index(r['cat_jour'])][int(h.split('H')[0])]+=r['pourcentage_validations'] or 0
    result=[]
    for id,name,line in [(71084,'Porte de Saint-Cloud',10),(71124,'Exelmans',10),(71169,"Porte d'Auteuil",11)]:
        days,lift=daily(totals[id])
        result.append(dict(hub=ids.index(id),id=id,name=name,line=line,hourly=hourly(days,profiles[id]),extra=lift))
        print(name,days,lift)
    return result

def surface(data,points):
    totals=co.defaultdict(co.Counter);profiles=co.defaultdict(lambda:co.defaultdict(lambda:[0]*24))
    weekends=co.defaultdict(co.Counter)
    for r in read('sd'):
        k=r['jour'][:10]
        assert '2026-04-01'<=k<='2026-06-30'
        if k<MATCH:totals[r['id_groupoflines']][k]+=r['n'] or 0
        if k in BRIDGE:weekends[r['id_groupoflines']][k]+=r['n'] or 0
    for r in read('sh'):
        if r['cat_jour'] in TYPES and 'H' in (r['trnc_horr_60'] or ''):
            profiles[r['id_groupofligne']][TYPES.index(r['cat_jour'])][int(r['trnc_horr_60'].split('H')[0])]+=r['pourcentage_validations'] or 0
    bygroup=co.defaultdict(list)
    for key,(group,name,tram,counts) in data["lines"].items():
        if group:bygroup[group].append(key)
    # A missing line identifier is not an empty bus. Pool the weekend ratio
    # across continuously reported lines and shrink sparse estimates toward it.
    def ratios(g):
        base=daily(totals[g])[0][3]
        return [n/base for n in weekends[g].values() if base and .5*base<=n<=1.5*base]
    samples={g:ratios(g) for g,keys in bygroup.items() if g in totals and not any(data['lines'][k][2] for k in keys)}
    typical=st.median(st.median(s) for s in samples.values() if len(s)==len(BRIDGE))
    lines=[];stops=co.defaultdict(list)
    for group,keys in sorted(bygroup.items()):
        if not profiles[group] or not totals[group]:continue
        paths=[path for k,path in data['paths'] if k in keys]
        allstops=set(sum(paths,[]))
        coords=[pos(*data['stops'][s]) for s in sorted(allstops)]
        tram=any(data['lines'][k][2] for k in keys)
        close=min(math.dist(p,(-1260,2128)) for p in coords)<1100
        if not tram and not close and not any(-400<x<8576 and -400<y<8576 for x,y in coords):continue
        name=data['lines'][keys[0]][1]
        days,lift=daily(totals[group])
        sample=samples.get(group,[])
        bridge=round((sum(sample)+2*typical)/(len(sample)+2),5) if not tram else 1
        counts=[sum(data['lines'][k][3][i] for k in keys) for i in range(120)]
        ix=len(lines)
        # Isolated daily spikes are weak evidence of football demand. Shrink
        # the three-game estimate toward zero on lines with noisy Saturdays.
        noise=st.median([abs(n-days[3]) for day,n in totals[group].items() if cat(day) in (2,3)] or [0])
        if not tram and lift:lift=round(lift*lift/(lift+noise))
        lines.append(dict(name=name,group=group,tram=tram,bridge=bridge,base=hourly(days,profiles[group]),runs=counts,
            extra=lift if close else 0,stops=max(2,round(st.mean(map(len,paths)))),xy=sum((list(x) for x in sorted(set(coords))),[])))
        for path in paths:
            for j,s in enumerate(path[:-1]):stops[s].append((ix,path,j))
    # For each boarding hub and reachable destination hub select timed,
    # directional paths. Only the closest part of the end walk is approximated.
    links={};times={};walk=[0]*len(points)
    for k,values in data['access'].items():walk[int(k)]=round(st.median(values))
    tree=STRtree([Point(x,y) for x,y in points])
    near={}
    for k,row in data['transfers'].items():
        src=int(k)
        for s,t in row.items():
            if s in data['rail']:
                dst=data['rail'][s]
                times[src,dst]=min(t,times.get((src,dst),99999))
            for ix,path,j in stops[s]:
                for z in range(j+1,min(j+13,len(path))):
                    stop=path[z]
                    if stop not in near:
                        p=Point(*pos(*data['stops'][stop]))
                        near[stop]=[(int(h),round(p.distance(tree.geometries[h]))) for h in tree.query(p,predicate='dwithin',distance=360)]
                    for dest,dist in near[stop]:
                        if dest==src:continue
                        cost=t+(z-j)*(85 if lines[ix]['tram'] else 100)+round(dist/1.2)
                        if cost>math.dist(points[src],points[dest])/1.15:continue
                        key=src,dest,ix
                        links[key]=min(links.get(key,(99999,)),(cost,t,z-j))
    print('surface routes',len(lines),'tram',sum(l['tram'] for l in lines),'links',len(links),'rail pairs',len(times))
    return dict(lines=lines,walk=walk,interchange=[x for pair,t in sorted(times.items()) for x in (*pair,t)],
        links=[x for key,v in sorted(links.items()) for x in (*key,*v)])

def roads():
    # Volumes per reporting trajectory keep outages from changing vehicle mix.
    modes=['Véhicules légers < 3,5t','van','Véhicules lourds > 3,5t','2 roues motorisées','Autobus et autocars','Trottinettes + vélos']
    flows=co.defaultdict(list)
    for r in read('m04'):
        if r['mode'] not in modes or not r['n'] or not r['t']:continue
        date=dt.datetime.fromisoformat(r['t'])
        if date.day not in TRAIN:
            flows[min(2,max(0,date.weekday()-4)),date.hour,r['mode']].append(r['volume']/r['n'])
    traffic=[round(st.median(flows[d,h,m]),2) for d in range(3) for h in range(24) for m in modes]
    # The approach runs through the western edge of the playable grid.
    sites={};records={};weekend=co.defaultdict(list)
    for day in ROAD_DAYS:
        start=dt.date(2026,4,1)+dt.timedelta(days=day-1)
        iso=start.isoformat()
        assert iso!=MATCH
        # Paris t_1h is the END of the interval. Local 23:00–24:00
        # is published at midnight in the following day's export.
        for r in read(iso)+read((start+dt.timedelta(days=1)).isoformat()):
            if r['etat_barre']!='Ouvert' or r['q']==None or r['k']==None:continue
            interval=dt.datetime.fromisoformat(r['t_1h'])-dt.timedelta(hours=1)
            if interval.date()!=start:continue
            pos0=pos(r['geo_point_2d']['lon'],r['geo_point_2d']['lat'])
            if not all(0<=x<=8176 for x in pos0):continue
            id=r['iu_ac'];h=interval.hour
            if iso in BRIDGE:weekend[id,h].append((r['q'],r['k']))
            if day<=30:
                sites[id]=pos0
                records[id,day,h]=r['q'],r['k']
    stations=[]
    for id,(x,y) in sorted(sites.items()):
        base=[];pressure=[]
        for d in range(3):
            for h in range(24):
                sample=[v for (k,day,i),v in records.items() if k==id and i==h and day not in TRAIN and min(2,max(0,dt.date(2026,4,day).weekday()-4))==d]
                base.append(round(st.median(v[0] for v in sample)) if len(sample)>=2 else -1)
                pressure.append(round(st.median(v[1] for v in sample),2) if len(sample)>=2 else 0)
        if min(base[24:48])<0:continue
        # Learn changes in hourly throughput, including drops when roads clog.
        # The late matches only have observations up to midnight.
        for h in range(24):
            sample=weekend[id,h]
            base.append(round(st.median(v[0] for v in sample)) if len(sample)>=2 else base[24+h])
            pressure.append(round(st.median(v[1] for v in sample),2) if len(sample)>=2 else pressure[24+h])
        changes=[];occupancy_changes=[]
        for offset in range(-3,3):
            diffs=[[],[]]
            for day,controls in TRAIN.items():
                obs=records.get((id,day,21+offset))
                peers=[records[id,t,21+offset] for t in controls if (id,t,21+offset) in records]
                if obs and peers:
                    for i in (0,1):diffs[i].append(obs[i]-st.median(v[i] for v in peers))
            # Require agreement across games and discount noisy differences.
            def effect(values):
                if len(values)<2:return 0
                center=st.median(values)
                spread=st.median(abs(x-center) for x in values)
                return center*abs(center)/(abs(center)+spread)*len(values)/(len(values)+3) if center else 0
            changes.append(round(effect(diffs[0])))
            occupancy_changes.append(round(effect(diffs[1]),3))
        stations.append(dict(id=int(id),x=x,z=y,baseline=base,occupancy=pressure,delta=changes,deltaK=occupancy_changes))
    print(len(stations),'complete Saturday counters')
    assert len(stations)>=15
    return dict(counters=stations,mix=traffic)

if __name__=='__main__':
    if '--fetch' in sys.argv:fetch()
    meta=json.loads((OUT/'ParisFootfall.json').read_bytes())
    points,ids,_=network()
    zones,od=commute(points)
    data=dict(version=2,zones=zones,od=od,gates=gates(ids),**roads(),**surface(json.loads((CACHE/'connections.json').read_bytes()),points))
    (OUT/'ParisMobility.json').write_text(json.dumps(data,ensure_ascii=False,separators=(',',':')))
