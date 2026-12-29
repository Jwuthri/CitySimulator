"""Verify the Paris street archive and the geometry serving GTFS calls offline."""
from collections import Counter
from pathlib import Path
import math
import struct

base=Path(__file__).resolve().parents[2]/'Assets/StreamingAssets/Regions'

def read(source,fmt):
    fmt='<'+fmt
    return struct.unpack(fmt,source.read(struct.calcsize(fmt)))

with (base/'ParisRegion.bin').open('rb') as f:
    magic,n,m,mask=read(f,'IIII')
    assert magic==0x50525331
    stations=[];central=set()
    for i in range(n):
        x,z,k,hall=read(f,'iiHB')
        stations.append((x,z))
        if hall or 0<=x<=8176 and 0<=z<=8176:central.add(i)
        f.read(k)
    required=set()
    for _ in range(m):
        line,count=read(f,'BH')
        stops=[read(f,'HiiB')[0] for j in range(count)]
        required.update((line,min(a,b),max(a,b)) for a,b in zip(stops,stops[1:]) if a!=b)

with (base/'ParisTracks.bin').open('rb') as f:
    magic,n=read(f,'II')
    assert magic==0x52544b31
    for _ in range(n):
        line,a,b,count=read(f,'BHHH')
        required.remove((line,a,b))
        points=[read(f,'ff') for j in range(count)]
        assert count>=2 and points[0]==stations[a] and points[-1]==stations[b]
        assert all(math.isfinite(x) and math.isfinite(z) for x,z in points)
    assert not required and not f.read(1)
    print(f'{n} links match the {m} regional train runs')

with (base/'ParisWorld.bin').open('rb') as f:
    magic,n=read(f,'II')
    assert magic==0x57504d31
    chunks=[read(f,'iiI') for i in range(n)]
    assert len({(x,z) for x,z,size in chunks})==n
    counts=Counter()
    for x,z,size in chunks:
        buf=f.read(size)
        assert len(buf)==size
        offset=0
        while offset<size:
            kind,h,low,nv,nr,nt=struct.unpack_from('<BHHHHI',buf,offset)
            assert 1<=kind<=6 and nv>=2 and nt%3==0
            assert bool(nr)==(kind in (1,3,6))
            offset+=13+4*nv
            if nr:
                assert max(struct.unpack_from(f'<{nr+nt}H',buf,offset))<nv
            counts[kind]+=1
            offset+=2*(nr+nt)
        assert offset==size
    assert not f.read(1)
    print(f'{n} chunks, {counts[1]} building features, {counts[2]} street features, {counts[6]} water polygons')

with (base/'ParisLife.bin').open('rb') as f:
    import numpy as np
    magic,size,hubs,nodes,count=read(f,'5I')
    assert magic==0x504c4631 and size==(base/'ParisWorld.bin').stat().st_size and hubs==len(stations)
    network=np.fromfile(f,dtype='<i4',count=nodes*5).reshape(nodes,5)
    lots=np.fromfile(f,dtype='<i4',count=count*5).reshape(count,5)
    assert not f.read(1)
    parent,district,width=network[:,2:].T
    assert np.all((parent>=-1)&(parent<np.arange(nodes)))
    assert np.all((district>=0)&(district<hubs)&(width>0))
    assert np.all(district[parent[parent>=0]]==district[parent>=0])
    assert central.isdisjoint(set(district))
    assert len(set(district[parent<0]))==(parent<0).sum()
    seed,x,z,road,capacity=lots.T
    assert np.all((road>=0)&(road<nodes)&(capacity>0)&(capacity<32))
    assert np.all(np.diff(district[road])>=0)
    archive=np.memmap(base/'ParisWorld.bin',mode='r',dtype='u1')
    assert len(np.unique(seed))==count and np.all(archive[seed]==1)
    assert np.max(np.linalg.norm(lots[:,1:3]/4-network[road,:2]/2,axis=1))<=75.2
    print(f'{count} distinct candidate buildings, {nodes} access nodes, {len(set(district))} suburban catchments')

with (base/'ParisLinks.bin').open('rb') as f:
    magic,roads,addresses,extra=read(f,'4I')
    assert magic==0x50475231 and (roads,addresses)==(nodes,count)
    links=np.fromfile(f,dtype='<i4',count=extra*2).reshape(extra,2)
    shells=np.fromfile(f,dtype='<u2',count=addresses*3).reshape(addresses,3)
    assert not f.read(1) and (shells>0).all()
    a,b=links.T
    assert ((0<=a)&(a<b)&(b<nodes)).all()
    assert not ((parent[a]==b)|(parent[b]==a)).any()
    assert len(np.unique(links,axis=0))==extra
    print(f'{extra} alternate street links, {(district[a]==district[b]).sum()} within catchments, {addresses} building envelopes')
