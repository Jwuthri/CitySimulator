"""Compile local activity anchors and bike-share routes from OpenFreeMap."""
import concurrent.futures
import io
import gzip
import json
import math
import struct
from pathlib import Path

import mapbox_vector_tile as vector
import numpy as np
import requests
from mapbox_vector_tile.Mapbox import vector_tile_pb2 as pb
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra
from scipy.spatial import cKDTree

from regions import config,mercator

NETWORKS=['bay-wheels','citi-bike-nyc','santander-cycles','docomo-cycle-tokyo','bicing','dubai-careem-bike']


def fetch(i,root):
    size,x,y,tiles=config(i)
    url=requests.get('https://tiles.openfreemap.org/planet',timeout=20).json()['tiles'][0]
    def tile(pair):
        a,b=pair
        file=root/f'{a}_{b}.pbf'
        if file.exists():return
        r=requests.get(url.format(x=a,y=b,z=14),timeout=50)
        r.raise_for_status()
        file.write_bytes(r.content)
    with concurrent.futures.ThreadPoolExecutor(3) as pool:
        list(pool.map(tile,tiles))
    print(i,len(tiles),'vector tiles',flush=True)


def streets(i,root,out,download=True):
    if download:fetch(i,root)
    network=NETWORKS[i-6]
    if download or not (root/network).exists():
        r=requests.get('https://api.citybik.es/v2/networks/'+network,timeout=35)
        r.raise_for_status()
        (root/network).write_bytes(r.content)
    size,x,y,tiles=config(i)
    nodes,edges,places={},{},{}
    categories={'railway':0,'station':0,'bus':1,'ferry_terminal':1,'subway':0,'shop':2,
                'restaurant':3,'cafe':3,'bar':3,'office':4,'college':4,'attraction':5,
                'museum':5,'theatre':5,'art_gallery':5,'hospital':6,'park':7}
    for a,b in tiles:
        raw=pb.tile()
        raw.ParseFromString((root/f'{a}_{b}.pbf').read_bytes())
        for n in reversed(range(len(raw.layers))):
            if raw.layers[n].name not in ('transportation','poi'):del raw.layers[n]
        data=vector.decode(raw.SerializeToString())
        for layer in ('poi','transportation'):
            if layer not in data:continue
            extent=data[layer]['extent']
            def pos(p):
                return (round(4088+size*(a+p[0]/extent-x),1),round(4088+size*(y-b-1+p[1]/extent),1))
            for f in data[layer]['features']:
                p=f['properties']
                c=p.get('class')
                g=f['geometry']
                if layer=='poi':
                    if c not in categories or g['type']!='Point':continue
                    name=p.get('name_en') or p.get('name:latin') or p.get('name') or ''
                    if not name:continue
                    px,pz=pos(g['coordinates'])
                    if min(px,pz)>=0 and max(px,pz)<8176:
                        places[(name,round(px),round(pz))]=dict(name=name[:65],kind=categories[c],x=px,z=pz)
                    continue
                cycle=p.get('subclass')=='cycleway'
                if not cycle and c not in ['minor','primary','secondary','tertiary','service','living_street']:continue
                if g['type'] not in ('LineString','MultiLineString') or p.get('access') in ('no','private'):continue
                for path in (g['coordinates'] if g['type']=='MultiLineString' else [g['coordinates']]):
                    for u,v in zip(path,path[1:]):
                        l,r=pos(u),pos(v)
                        if min(*l,*r)<0 or max(*l,*r)>8176 or l==r:continue
                        m,n=nodes.setdefault(l,len(nodes)),nodes.setdefault(r,len(nodes))
                        length=math.dist(l,r)
                        cost=length*(.62 if cycle else 1.55 if c in ('primary','secondary') else 1)
                        value=(cost,length,2 if cycle else 0,3 if cycle else 27 if c in ('primary','secondary') else 17)
                        if p.get('oneway')!=-1:edges[m,n]=value
                        if p.get('oneway')!=1:edges[n,m]=value
    coords=list(nodes)
    tree=cKDTree(coords)
    pairs=list(edges)
    graph=csr_matrix(([e[0] for e in edges.values()],tuple(zip(*pairs))),shape=(len(nodes),len(nodes)))
    from scipy.sparse.csgraph import connected_components
    _,labels=connected_components(graph,connection='strong')
    core=np.where(labels==np.bincount(labels).argmax())[0]
    connected=cKDTree(np.array(coords)[core])
    docks=[]
    for station in json.loads((root/network).read_bytes())['network']['stations']:
        a,b=mercator(station['latitude'],station['longitude'])
        point=(4088+(a-x)*size,4088+(y-b)*size)
        if max(*point)>8176 or min(*point)<0:continue
        dist,node=tree.query(point)
        along,access=connected.query(point)
        if along<85:node=int(core[access])
        if dist>150:continue
        docks.append(((int(station['id'][:15],16)^int(station['id'][-15:],16)),station['name'],point,int(node)))
    if len({d[0] for d in docks})!=len(docks):raise ValueError('Duplicate bike station key')
    if len(docks)<10:raise ValueError('Insufficient stations')
    used={}
    with io.BytesIO() as payload:
        def add(fmt,*args):payload.write(struct.pack('<'+fmt,*args))
        npaths=0
        for id_,name,point,node in docks:
            cost,prev=dijkstra(graph,indices=node,limit=4600 if i==11 else 2800,return_predecessors=True)
            options=[]
            for j,(_,_,_,target) in enumerate(docks):
                if not 140<cost[target]<(4600 if i==11 else 2800):continue
                options.append((cost[target],j,target))
            options.sort()
            # Include longer trips among nearby docks in dense neighbourhoods.
            options=options[:8]+options[8::max(1,(len(options)-8)//12)][:12]
            title=name.encode()
            add('qH',id_,len(title));payload.write(title)
            add('ffffB',*point,*coords[node],len(options))
            for _,j,target in options:
                walk=[]
                length=share=0
                while target!=node:
                    back=int(prev[target])
                    edge=(back,target)
                    _,d,kind,_=edges[edge]
                    length+=d
                    if kind:share+=d
                    walk.append(used.setdefault(edge,len(used)))
                    target=back
                add('HHBH',j,round(length),round(255*share/length),len(walk))
                add('I'*len(walk),*reversed(walk))
                npaths+=1
        with gzip.open(out/f'Bikes{i}.bin','wb') as stream:
            stream.write(struct.pack('<4sii',b'VEL1',len(used),len(docks)))
            for u,v in used:
                _,_,kind,offset=edges[u,v]
                stream.write(struct.pack('<ffBBBB',*coords[u],kind,offset,0,0))
            stream.write(payload.getvalue())
    (out/f'Places{i}.json').write_text(json.dumps(dict(places=list(places.values())),ensure_ascii=False,separators=(',',':')))
    print(i,len(places),'POIs',len(docks),'docks',npaths,'bike routes',flush=True)


if __name__=='__main__':
    root=Path('Build/inputs/World')
    root.mkdir(exist_ok=True,parents=True)
    for city in range(6,12):
        streets(city,root,Path('Assets/StreamingAssets/Regions'))
