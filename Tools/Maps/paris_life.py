"""Bake road access and simulated address candidates from the local Paris survey."""
import struct
import numpy as np
from scipy.spatial import cKDTree
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra, connected_components
from paris_world import hubs, out

def survey():
    data=(out/'ParisWorld.bin').read_bytes()
    magic,n=struct.unpack_from('<II',data)
    assert magic==0x57504d31
    offset=8+12*n
    roads=[]; buildings=[]
    for i in range(n):
        u,v,length=struct.unpack_from('<iiI',data,8+i*12)
        end=offset+length
        while offset<end:
            kind,h,base,m,r,k=struct.unpack_from('<BHHHHI',data,offset)
            seed=offset
            offset+=13
            if kind==2 and h<115 or kind==1 and base<20:
                pts=list(struct.iter_unpack('<hh',data[offset:offset+m*4]))
                if kind==2:
                    x,z=pts[0]
                    for a,b in pts[1:]:
                        div=1+int(((a-x)**2+(b-z)**2)**.5/480)
                        for j in range(div):
                            roads.append((u*8192+x+(a-x)*j//div,v*8192+z+(b-z)*j//div,
                                          u*8192+x+(a-x)*(j+1)//div,v*8192+z+(b-z)*(j+1)//div,h))
                        x,z=a,b
                else:
                    area=abs(sum(x*b-a*z for (x,z),(a,b) in zip(pts,pts[1:]+pts[:1])))/512
                    if area>=50:
                        x,z=zip(*pts)
                        buildings.append((seed,u*512+sum(x)/(16*m),v*512+sum(z)/(16*m),area*max(1,h/32),max(x)-min(x),max(z)-min(z),h))
            offset+=4*m+2*(r+k)
        assert offset==end
    return np.array(roads),np.array(buildings),len(data)

def build():
    edges,lots,size=survey()
    print('survey',len(edges),len(lots),flush=True)
    stops=list(hubs(include_hall=True))
    stations=np.array([(x,z) for x,z,_,_ in stops])
    # The TER hall at Bercy is outside the tile rectangle, but the city
    # manages its station. Use the same ownership rule as ParisRegion.cs.
    outside=np.array([i for i,(x,z,_,hall) in enumerate(stops)
                      if not hall and not (0<=x<=8176 and 0<=z<=8176)])
    # Weld survey seams. Dijkstra with a virtual source preserves each station
    # catchment even where a nearby river makes straight-line distance misleading.
    xy,inv=np.unique(np.rint(edges[:,:4].reshape(-1,2)/8),axis=0,return_inverse=True)
    xy*=.5
    a,b=inv.reshape(-1,2).T
    widths=np.zeros(len(xy),int)
    for idx in (a,b):np.maximum.at(widths,idx,edges[:,4])
    tree=cKDTree(xy)

    graph=csr_matrix((np.maximum(.01,np.linalg.norm(xy[a]-xy[b],axis=1)),(a,b)),shape=(len(xy),)*2)
    # Stations often sit on a private driveway disconnected from the main
    # network. Prefer a nearby through street over those isolated fragments.
    _,labels=connected_components(graph,directed=False)
    through=np.where((np.bincount(labels)[labels]>=150)&(widths>=45))[0]
    delta,index=cKDTree(xy[through]).query(stations[outside])
    _,closest=tree.query(stations[outside])
    roots=np.where(delta<=190,through[index],closest)
    dist,prev,origin=dijkstra(graph,directed=False,indices=roots,return_predecessors=True,min_only=True,limit=5000)
    district=np.full(len(xy),-1)
    district[roots]=outside
    keep=np.where(np.isfinite(dist))[0]
    near,node=cKDTree(xy[keep]).query(lots[:,1:3])
    node=keep[node]
    valid=np.where((near<75)&(dist[node]<3900))[0]
    # Occupy the largest plausible building in each small block. Keep the
    # original byte offset so clearing a polygon also removes its address.
    cells=np.floor(lots[valid,1:3]/43).astype(np.int64)
    key=cells[:,0]*1000000+cells[:,1]
    order=np.lexsort((lots[valid,0],-lots[valid,3],key))
    pick=valid[order[np.r_[True,np.diff(key[order])!=0]]]
    node=node[pick]; lots=lots[pick]
    hub=district[origin[node]]
    order=np.lexsort((lots[:,0].astype(np.int64)*48271%2147483647,hub))
    node=node[order];lots=lots[order];hub=hub[order]
    # Preserve alternate streets and intersections within each serviced basin.
    # Keep the original tree for access times and fallback routes.
    used=np.zeros(len(xy),bool)
    current=np.unique(np.r_[node,np.where((dist<4000)&np.isin(origin, np.unique(origin[node])))[0]])
    while len(current):
        used[current]=True
        current=prev[current]
        current=current[current>=0]
        current=current[~used[current]]
    ids=np.where(used)[0]
    ids=ids[np.argsort(dist[ids],kind='stable')]
    index=np.full(len(xy),-1)
    index[ids]=np.arange(len(ids))
    parent=np.where(prev[ids]<0,-1,index[np.maximum(0,prev[ids])])
    assert (parent<np.arange(len(ids))).all() and min(hub)>=0
    rows=np.column_stack((xy[ids]*2,parent,district[origin[ids]],widths[ids]))
    # Capacity follows simulated floor space and is scaled to the game census.
    capacity=np.clip(np.sqrt(lots[:,3])/5,2,22).astype(int)
    sites=np.column_stack((lots[:,0],np.rint(lots[:,1:3]*4),index[node],capacity))
    print(len(ids),'nodes',len(lots),'addresses',len(set(hub)),'districts',sum(capacity),'slots')
    pair=(index[a]>=0)&(index[b]>=0)&(a!=b)&(prev[a]!=b)&(prev[b]!=a)
    links=np.unique(np.sort(np.column_stack((index[a[pair]],index[b[pair]])),axis=1),axis=0)
    with (out/'ParisLinks.bin').open('wb') as db:
        db.write(struct.pack('<4I',0x50475231,len(ids),len(sites),len(links)))
        links.astype('<i4').tofile(db)
        lots[:,4:7].clip(1,65535).astype('<u2').tofile(db)
    print(len(links),'alternate street links')
    with (out/'ParisLife.bin').open('wb') as db:
        db.write(struct.pack('<5I',0x504c4631,size,len(stations),len(ids),len(sites)))
        rows.astype('<i4').tofile(db)
        sites.astype('<i4').tofile(db)

if __name__=='__main__':build()
