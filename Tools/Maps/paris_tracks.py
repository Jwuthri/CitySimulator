"""Join scheduled calls to the IDFM alignments, including express sections."""
from paris_world import cache, out, hubs, step,cx,cy,tile,json,math,struct
from regions import mercator
from collections import defaultdict,Counter
import networkx as nx
from scipy.spatial import cKDTree
from shapely.geometry import LineString

def point(lon,lat):
    x,y=mercator(lat,lon)
    return (round(4088+(x-cx)*step,2),round(4088+(cy-y)*step,2))

stations=[(x,z) for x,z,_ in hubs()]
names=[r['name'] for r in json.loads((out/'ParisRail.json').read_text())['routes']]+['TER']
draw=defaultdict(list)
for f in json.loads((cache/'traces-du-reseau-ferre-idf.geojson').read_text())['features']:
    key=f['properties']['res_com']
    if key.startswith('TER'):key='TER'
    if key not in names:continue
    pts=[point(*p) for p in f['geometry']['coordinates']]
    if len(pts)>=2:draw[names.index(key)].append(pts)
edges=defaultdict(set)
with (out/'ParisRegion.bin').open('rb') as db:
    def read(fmt):return struct.unpack('<'+fmt,db.read(struct.calcsize('<'+fmt)))
    _,nh,nt,_=read('IIII')
    for _ in range(nh):db.read(read('iiHB')[2])
    for _ in range(nt):
        l,n=read('BH')
        calls=[read('HiiB')[0] for j in range(n)]
        edges[l].update((min(a,b),max(a,b)) for a,b in zip(calls,calls[1:]) if a!=b)
# A shared platform needs a through tangent. Parent-stop positions can be
# displaced from the rail alignment, especially at large interchanges.
def approaches(links):
    import numpy as np
    arms=defaultdict(list)
    for (a,b),path in links.items():
        route=LineString(path)
        for h,sign in [(a,1),(b,-1)]:
            if route.length<140:continue
            v=np.array(route.interpolate(125*sign).coords[0])-stations[h]
            arms[h].append(v/max(1,np.linalg.norm(v)))
    for key,path in links.items():
        if LineString(path).length<340:continue
        for h in key:
            route=LineString(path)
            rows=arms[h]
            if len(rows)>1:
                v=np.array(route.interpolate(125).coords[0])-path[0]
                u=v/max(1,np.linalg.norm(v))
                opposite=min(rows,key=lambda r:np.dot(r,u))
                if np.dot(opposite,u)<-.5:
                    axis=(u-opposite)/np.linalg.norm(u-opposite)
                    samples=[path[0]]
                    for d in range(15,146,10):
                        point=np.array(route.interpolate(d).coords[0])
                        blend=max(0,min(1,(d-55)/95))
                        blend=blend*blend*(3-2*blend)
                        samples.append(tuple((1-blend)*(np.array(path[0])+axis*d)+blend*point))
                    length=0
                    for last,pt in zip(path,path[1:]):
                        length+=math.dist(last,pt)
                        if length>150:samples.append(pt)
                    path=samples
            path.reverse()
        links[key]=path

alltiles=set()
with (out/'ParisTracks.bin').open('wb') as outdb:
    outdb.write(struct.pack('<II',0x52544b31,sum(map(len,edges.values()))))
    for line,pairs in sorted(edges.items()):
        graph=nx.Graph()
        for row in draw[line]:
            for p,q in zip(row,row[1:]):
                if p!=q:graph.add_edge(p,q,weight=math.dist(p,q))
        nodes=list(graph)
        if nodes:
            tree=cKDTree(nodes)
            for a,b in tree.query_pairs(5):
                if not graph.has_edge(nodes[a],nodes[b]):graph.add_edge(nodes[a],nodes[b],weight=math.dist(nodes[a],nodes[b]))
        good=0;links={}
        for a,b in sorted(pairs):
            p=stations[a];q=stations[b];direct=math.dist(p,q)
            path=[]
            if nodes:
                dist,idx=tree.query([p,q],k=1)
                if max(dist)<450:
                    try:
                        path=nx.shortest_path(graph,nodes[idx[0]],nodes[idx[1]],weight='weight')
                        if len(path)<2 or LineString(path).length>direct*3+350:path=[]
                    except nx.NetworkXNoPath:pass
            if path:
                good+=1
                path=list(LineString(path).simplify(1.2).coords)
                # Ease platform-coordinate deviations into the track at both ends.
                for end in (p,q):
                    delta=(end[0]-path[0][0],end[1]-path[0][1])
                    travelled=0
                    for k in range(len(path)-1):
                        s=max(0,1-travelled/max(200,math.hypot(*delta)*3))
                        u,v=path[k]
                        travelled+=math.dist(path[k],path[k+1])
                        path[k]=(u+delta[0]*s,v+delta[1]*s)
                    path.reverse()
                path[0],path[-1]=p,q
            else:path=[p,q]
            links[a,b]=path
        if line!=31:approaches(links)
        for (a,b),path in links.items():
            outdb.write(struct.pack('<BHHH',line,a,b,len(path)))
            for v in path:outdb.write(struct.pack('<ff',*v))
            if line!=31:
                for v,w in zip(path,path[1:]):
                    n=max(1,math.ceil(math.dist(v,w)/250))
                    for i in range(n):
                        x,z=(v[j]+(w[j]-v[j])*i/n for j in (0,1))
                        alltiles.add(tile(x,z))
        print(names[line],good,len(pairs),flush=True)
(cache/'corridors.json').write_text(json.dumps(sorted(alltiles)))
print(len(alltiles))
