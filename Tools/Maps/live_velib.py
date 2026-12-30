"""Build the Live Paris Vélib network. Requires osmium, scipy, numpy, requests."""
import argparse
from collections import defaultdict
import gzip
import json
import math
from pathlib import Path
import struct

import numpy as np
import osmium
import requests
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import connected_components, dijkstra
from scipy.spatial import cKDTree

from live_transit import ROOT, world

CACHE = ROOT/'Build/inputs/ParisVelib'
OUT = ROOT/'Assets/StreamingAssets/Regions/ParisVelib.bin'
BASE = 'https://velib-metropole-opendata.smovengo.cloud/opendata/Velib_Metropole/'
CITY = 'https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/'
PBF = 'https://download.geofabrik.de/europe/france/ile-de-france-latest.osm.pbf'
# Only comparable, complete weeks. Update alongside the network edition.
WINDOW = "date >= date'2026-11-23' and date < date'2026-12-21'"


def download(name,url,**args):
    output=CACHE/name
    with requests.get(url,params=args,stream=True,timeout=120) as response:
        response.raise_for_status()
        with output.with_suffix('.part').open('wb') as f:
            for block in response.iter_content(1024*512):
                f.write(block)
    output.with_suffix('.part').replace(output)


def inputs():
    CACHE.mkdir(parents=True,exist_ok=True)
    download('information.json',BASE+'station_information.json')
    download('lanes.geojson',CITY+'amenagements-cyclables/exports/geojson')
    download('sites.json',CITY+'comptage-velo-compteurs/exports/json')
    download('intensity.json',CITY+'comptage-velo-donnees-compteurs/exports/json',
             where=WINDOW,select='id, name, avg(sum_counts) as average, count(*) as samples',group_by='id, name')
    download('trajectories.json',CITY+'comptage-multimodal-sites-et-trajectoires-de-comptage/exports/json')
    download('multimodal.json',CITY+'comptage-multimodal-comptages/exports/json',
             where="mode='Vélos' and "+WINDOW.replace('date ','t '),
             select='id_trajectoire, avg(nb_usagers) as average, count(*) as samples',group_by='id_trajectoire')
    download('region.osm.pbf',PBF)


def read(name):
    return json.loads((CACHE/name).read_bytes())


STREET,BAND,TRACK,SHARED,CONTRA,GREEN=range(6)
FACILITIES={'piste cyclable':TRACK,'bande cyclable':BAND,'voie verte':GREEN,
            'couloir bus ouvert aux vélos':SHARED,'double-sens cyclable simple':CONTRA,'vélorue':GREEN}
COST=[1.7,1.04,.91,1.23,1.48,.96]


def paris_lanes():
    features=read('lanes.geojson')['features']
    latest=max(row['properties']['date_export'] or '' for row in features)
    lanes=defaultdict(dict)
    for rec in features:
        p=rec['properties']
        if p['date_export']!=latest or p['amenagement'] not in FACILITIES or not p['osm_id']:continue
        forward=p['sens']!='sens contraire de la voie'
        lanes[int(p['osm_id'])][forward]=FACILITIES[p['amenagement']]
    print('Paris cycle facilities',latest,len(lanes),'OSM ways')
    return lanes


def network():
    lanes=paris_lanes()
    nodes={}
    segments={}
    coords=[]
    lights=set()
    closed=set()
    hits=set()
    roads={'primary':4.2,'secondary':3.6,'tertiary':3.1,'unclassified':2.3,
           'residential':2.15,'living_street':1.3,'service':1.35,'cycleway':0.48,'path':.42,
           'footway':.42,'pedestrian':.6,'track':.62,'busway':1.4}
    banned=('private','no','use_sidepath','dismount','customers','delivery')
    def index(n):
        if n.ref not in nodes:
            nodes[n.ref]=len(coords)
            coords.append((n.lon,n.lat))
        return nodes[n.ref]
    # Node IDs, not geometric crossings, determine connectivity at bridges.
    class Graph(osmium.SimpleHandler):
        def node(self,n):
            if n.tags.get('highway')=='traffic_signals':lights.add(n.id)
            if n.tags.get('bicycle') in banned or n.tags.get('barrier') in ('wall','fence','block'):
                closed.add(n.id)

        def way(self,w):
            highway=w.tags.get('highway')
            if not highway or len(w.nodes)<2:return
            h=highway.removesuffix('_link')
            if h not in roads:return
            first=w.nodes[0]
            if not first.location.valid() or not (2.14<first.lon<2.56 and 48.726<first.lat<48.976):return
            t=dict(w.tags)
            bike=t.get('bicycle')
            explicit=bike in ('yes','designated','permissive','official')
            if bike in banned or t.get('area')=='yes':return
            if not explicit and (t.get('access') in banned or t.get('vehicle') in banned or
                h in ('footway','pedestrian','path','busway') or t.get('service') in ('driveway','parking_aisle')):return
            if t.get('motorroad')=='yes' or t.get('construction'):return
            way=lanes.get(w.id,{})
            if way:hits.add(w.id)
            one=t.get('oneway','yes' if t.get('junction')=='roundabout' else 'no')
            rule=t.get('oneway:bicycle',one)
            both=t.get('cycleway:both',t.get('cycleway',''))
            bridge=t.get('bridge','no')!='no'
            directions=[]
            for forward in (True,False):
                if t.get('bicycle:'+('forward' if forward else 'backward')) in banned:continue
                side=t.get('cycleway:'+('right' if forward else 'left'),both)
                opposite=any(v.startswith('opposite') for v in (side,both,t.get('cycleway:left','')))
                reverse=forward and rule=='-1' or not forward and rule in ('yes','1','true')
                if reverse and ('oneway:bicycle' in t or not (opposite or forward in way)):continue
                if h=='cycleway':kind=TRACK
                elif h in ('path','footway','pedestrian','track'):kind=GREEN
                elif forward in way:kind=way[forward]
                elif 'track' in side:kind=TRACK
                elif 'lane' in side and side!='shared_lane':kind=BAND
                elif reverse or opposite and not forward:kind=CONTRA
                elif h=='busway' or side in ('shared_lane','share_busway'):kind=SHARED
                else:kind=STREET
                if h=='primary' and kind==STREET and not explicit:continue
                width=roads[h]
                if one in ('yes','1','-1') and h not in ('cycleway','path'):width*=.74
                if h not in ('cycleway','footway','path','track','pedestrian'):
                    width+=.7 if kind==TRACK else .22 if kind==BAND else 0
                factor=COST[kind]*(1.36 if h=='secondary' and kind==STREET else 1)
                directions.append((forward,kind,round(width*10),bridge,factor))
            if not directions:return
            prev=None
            for n in w.nodes:
                if not n.location.valid() or n.ref in closed:
                    prev=None
                    continue
                cur=index(n)
                if prev is not None and cur!=prev:
                    for forward,kind,width,high,factor in directions:
                        edge=(prev,cur) if forward else (cur,prev)
                        if edge not in segments or factor<segments[edge][-1]:
                            segments[edge]=(kind,width,high,factor)
                prev=cur
    Graph().apply_file(str(CACHE/'region.osm.pbf'),locations=True,idx='flex_mem')
    xy=world(coords)
    signals=np.zeros(len(coords),np.uint8)
    signals[[nodes[n] for n in lights if n in nodes]]=1
    print('Matched Paris ways',len(hits),'nodes',len(xy),'directed edges',len(segments),'signals',sum(map(int,signals)))
    if len(hits)<5500:raise ValueError('Check OSM and Paris lane editions')
    a,b=np.asarray(list(segments),np.int32).T
    kind,width,high,factor=np.asarray(list(segments.values())).T
    np.savez(CACHE/'graph.npz',xy=xy,signals=signals,a=a,b=b,kind=kind.astype('u1'),
             width=width.astype('u1'),high=high.astype('u1'),factor=factor.astype('f4'))


def compile_routes():
    graph=np.load(CACHE/'graph.npz')
    xy,signals,a,b,kind,width,high,factor=(graph[k] for k in ('xy','signals','a','b','kind','width','high','factor'))
    # Project each dock onto an actual traversable segment. Splitting both
    # directions at the same point avoids jumps to distant intersections.
    points=sorted(read('information.json')['data']['stations'],key=lambda s:s['station_id'])
    docks=world([(s['lon'],s['lat']) for s in points])
    n=len(xy)
    _,component=connected_components(csr_matrix((np.ones(len(a)),(a,b)),shape=(n,n)),
                                      directed=True,connection='strong')
    main=np.argmax(np.bincount(component))
    valid=np.flatnonzero(component==main)
    allowed=np.flatnonzero((component[a]==main)&(component[b]==main))
    gaps,snap=cKDTree(xy[valid]).query(docks)
    snap=valid[snap]
    _,near=cKDTree((xy[a[allowed]]+xy[b[allowed]])*.5).query(docks,k=55)
    segments=defaultdict(list)
    added=[]
    for i,ids in enumerate(allowed[near]):
        u,v=xy[a[ids]],xy[b[ids]]
        vector=v-u
        t=np.clip(((docks[i]-u)*vector).sum(1)/np.maximum(.01,(vector**2).sum(1)),0,1)
        delta=np.linalg.norm(docks[i]-u-t[:,None]*vector,axis=1)
        k=delta.argmin()
        if delta[k]+.5>=gaps[i]:continue
        edge=ids[k]
        left,right=a[edge],b[edge]
        if left>right:left,right=right,left
        snap[i]=n+len(added)
        gaps[i]=delta[k]
        pos=u[k]+t[k]*vector[k]
        segments[left,right].append((np.linalg.norm(pos-xy[left]),snap[i]))
        added.append(pos)
    extras=[]
    for j in np.flatnonzero(np.isin(a,[k for pair in segments for k in pair])):
        pair=tuple(sorted((a[j],b[j])))
        if pair not in segments:continue
        chain=[k for _,k in sorted(segments[pair],reverse=a[j]>b[j])]+[b[j]]
        b[j]=chain[0]
        extras.extend((j,x,y) for x,y in zip(chain,chain[1:]))
    indices,left,right=np.array(extras).T
    a,b=np.r_[a,left],np.r_[b,right]
    kind,width,high,factor=[np.r_[values,values[indices]] for values in (kind,width,high,factor)]
    xy=np.vstack((xy,added))
    signals=np.pad(signals,(0,len(added)))
    # A small preference for corridors with recorded cycling activity. These
    # counters include privately owned bikes, so cannot produce Vélib trips.
    average={int(s['id']):s['average'] for s in read('intensity.json') if s['samples']>=168}
    sites={int(s['id']):list(map(s['coordinates'].get,('lon','lat'))) for s in read('sites.json')
           if int(s['id']) in average and s['coordinates']}
    # The second counter network publishes movements through intersections.
    # Use its busiest measured direction instead of summing turns twice.
    traffic={s['id_trajectoire']:s['average'] for s in read('multimodal.json') if s['samples']>=168}
    for row in read('trajectories.json'):
        flow=traffic.get(row['id_trajectoire'],0)
        if not flow or not row['coordonnees_geo']:continue
        key='modal-'+str(row['id_site'])
        sites[key]=[row['coordonnees_geo']['lon'],row['coordonnees_geo']['lat']]
        average[key]=max(average.get(key,0),flow)
    counts=np.array([average[i] for i in sites])
    distance,site=cKDTree(world(list(sites.values()))).query(xy)
    favour=np.clip(1-distance/125,0,1)*np.minimum(1,counts[site]/200)
    factor*=1-.085*favour[a]
    lengths=np.linalg.norm(xy[b]-xy[a],axis=1)
    costs=np.maximum(.1,lengths)*factor+signals[b]*8
    net=csr_matrix((costs,(a,b)),shape=(len(xy),len(xy)))
    print(len(sites),'count sites, connected nodes',len(valid),'stations',len(points),
          'snap median/95%/maximum',np.round(np.percentile(gaps,[50,95,100]),1))
    assert len(points)>1400 and np.percentile(gaps,95)<60
    # Store each directed segment start once. Routes share the same geometry
    # and lane attributes. Avoid doing city-wide graph searches on the player.
    edges={(int(u),int(v)):i for i,(u,v) in enumerate(zip(a,b))}
    rng=np.random.default_rng(5)
    profiles=[]
    used={}
    km=lanekm=0
    for i,src in enumerate(snap):
        distances=np.linalg.norm(docks-docks[i],axis=1)
        options=[]
        if gaps[i]<=85:
            weights,prev=dijkstra(net,indices=src,limit=9200,return_predecessors=True)
            feasible=np.isfinite(weights[snap]) & (gaps<=85)
            ratio=weights[snap]/np.maximum(distances,1)
            for low,hi,limit in ((350,1100,8),(1100,2300,12),(2300,3800,10),(3800,5700,5)):
                available=np.flatnonzero(feasible & (distances>=low) & (distances<hi) & (ratio<3.25))
                if len(available)>limit:
                    # Retain variety around each dock, weighted by cycle route quality.
                    p=1/np.maximum(.8,ratio[available])**3
                    available=rng.choice(available,limit,replace=False,p=p/p.sum())
                for j in available:
                    chain=[]
                    at=int(snap[j])
                    while at!=src:
                        before=int(prev[at])
                        chain.append(edges[before,at])
                        at=before
                    chain.reverse()
                    length=lengths[chain].sum()
                    if not 280<=length<=7400 or len(chain)<3 or length>distances[j]*2.15:continue
                    lane=lengths[chain][np.isin(kind[chain],[BAND,TRACK,GREEN])].sum()
                    km+=length/1000
                    lanekm+=lane/1000
                    path=np.array([used.setdefault(e,len(used)) for e in chain],'<i4')
                    options.append((j,length,lane/length,path))
        profiles.append(options)
        if i%250==0:print('dock',i,len(used),'segments used')
    total=sum(map(len,profiles))
    print(total,'candidates',len(used),'shared segments',round(km),'km',
          round(100*lanekm/km,1),'% bike facilities',sum(bool(v) for v in profiles),'routable stations')
    assert total>=30000 and lanekm/km>.25 and sum(bool(v) for v in profiles)>=1450
    with gzip.GzipFile(str(OUT.with_suffix('.part')),mode='wb',compresslevel=4,mtime=0) as f:
        def put(fmt,*args):
            f.write(struct.pack('<'+fmt,*args))
        put('4sII',b'VEL1',len(used),len(points))
        for edge in used:
            node=a[edge]
            put('ffBBBB',*xy[node],kind[edge],width[edge],high[edge],signals[node])
        for i,station in enumerate(points):
            name=station['name'].encode()
            put('qH',station['station_id'],len(name))
            f.write(name)
            put('ffffB',*docks[i],*xy[snap[i]],len(profiles[i]))
            for dest,length,share,indices in profiles[i]:
                put('HHBH',dest,round(length),round(255*share),len(indices))
                f.write(indices.tobytes())
    OUT.with_suffix('.part').replace(OUT)


def sample():
    # A small, explicitly labelled replay for offline sessions and the one
    # minute before a second status snapshot is available. Only station totals.
    shots={}
    for f in sorted((CACHE/'samples').glob('*.json')):
        data=json.loads(f.read_bytes())
        shots[data['lastUpdatedOther']]=data['data']['stations']
    if len(shots)<3:raise ValueError("Record at least three different GBFS updates first")
    selected=sorted(shots)[-18:]
    print('Saved',len(selected),'Vélib snapshots over',selected[-1]-selected[0],'seconds')
    with gzip.GzipFile(str(OUT.with_name('ParisVelibSample.bin')),mode='wb',mtime=0) as f:
        f.write(struct.pack('<4sH',b'VS01',len(selected)))
        for t in selected:
            f.write(struct.pack('<qH',t,len(shots[t])))
            for s in shots[t]:
                kinds={k:v for r in s['num_bikes_available_types'] for k,v in r.items()}
                f.write(struct.pack('<qHHHB',s['station_id'],kinds.get('mechanical',0),kinds.get('ebike',0),
                    s['num_docks_available'],s['is_installed']+2*s['is_renting']+4*s['is_returning']))


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--cached',action='store_true')
    parser.add_argument('--routes-only',action='store_true')
    parser.add_argument('--sample',action='store_true',help='Pack available GBFS samples rather than updating routes')
    parser.add_argument('--record',type=int,default=0,help='Number of one-minute GBFS samples to capture')
    args=parser.parse_args()
    if args.record:
        import time
        (CACHE/'samples').mkdir(parents=True,exist_ok=True)
        for n in range(args.record):
            if n:time.sleep(61)
            download('samples/'+str(int(time.time()))+'.json',BASE+'station_status.json')
    if args.record or args.sample:sample()
    else:
        if not args.routes_only:
            if not args.cached:inputs()
            network()
        compile_routes()
