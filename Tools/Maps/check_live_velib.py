"""Verify compact Vélib routes and archived inventory against cached source data."""
from pathlib import Path
import gzip
import json
import struct

import numpy as np
from live_transit import world

ROOT=Path(__file__).resolve().parents[2]
CACHE=ROOT/'Build/inputs/ParisVelib'
OUT=ROOT/'Assets/StreamingAssets/Regions'


def check():
    data=json.loads((CACHE/'information.json').read_bytes())['data']['stations']
    source={row['station_id']:row for row in data}
    ids=[]
    locations=[]
    options=[]
    with gzip.open(OUT/'ParisVelib.bin') as stream:
        def read(fmt):
            fmt=struct.Struct('<'+fmt)
            return fmt.unpack(stream.read(fmt.size))
        magic,segments,stations=read('4sII')
        assert magic==b'VEL1' and stations==len(source)
        geo=np.frombuffer(stream.read(segments*12),dtype=[('pt','<f4',(2,)),('kind','u1'),
                          ('offset','u1'),('bridge','u1'),('signal','u1')])
        assert np.isfinite(geo['pt']).all() and geo['kind'].max()<=5
        assert geo['bridge'].max()<=1 and geo['signal'].max()<=1 and geo['offset'].max()<60
        for _ in range(stations):
            key,n=read('qH')
            ids.append(key)
            assert stream.read(n).decode()==source[key]['name']
            x,z,ax,az,count=read('ffffB')
            assert np.allclose(world([(source[key]['lon'],source[key]['lat'])])[0],[x,z],rtol=0,atol=.002)
            locations.append((ax,az))
            assert count==0 or np.hypot(x-ax,z-az)<=85.01
            for j in range(count):
                dest,length,grade,n=read('HHBH')
                route=np.frombuffer(stream.read(n*4),'<i4')
                options.append((len(ids)-1,dest,length,grade,route))
        assert stream.read(1)==b'' and set(ids)==set(source)
    stations=np.asarray(locations)
    km=0
    lane_km=0
    for start,dest,length,share,path in options:
        assert start!=dest and 0<=dest<len(ids) and len(path)>=3 and path.min()>=0
        nodes=geo[path]
        assert np.array_equal(nodes['pt'][0],stations[start])
        steps=np.diff(np.vstack((nodes['pt'],stations[dest])),axis=0)
        d=np.hypot(*steps.T)
        assert abs(d.sum()-length)<.56 and 280<=length<=7400
        facilities=d[np.isin(nodes['kind'],(1,2,5))].sum()
        assert abs(facilities/d.sum()*255-share)<.55
        km+=d.sum()/1000
        lane_km+=facilities/1000
    print(len(ids),'stations,',len(options),'routes,',round(100*lane_km/km,1),'% dedicated or greenway')
    files={}
    for src in sorted((CACHE/'samples').glob('*.json')):
        sample=json.loads(src.read_bytes())
        files[sample['lastUpdatedOther']]=src
    with gzip.open(OUT/'ParisVelibSample.bin') as stream:
        magic,n=read('4sH')
        assert magic==b'VS01' and n>=3
        last=0
        for _ in range(n):
            stamp,count=read('qH')
            assert stamp>last
            last=stamp
            snapshot=json.loads(files[stamp].read_bytes())['data']['stations']
            assert count==len(snapshot)
            for row in snapshot:
                key,classic,electric,spaces,flags=read('qHHHB')
                bikes={k:v for part in row['num_bikes_available_types'] for k,v in part.items()}
                assert key==row['station_id'] and spaces==row['num_docks_available']
                assert classic==bikes.get('mechanical',0) and electric==bikes.get('ebike',0)
                assert flags==row['is_installed']+2*row['is_renting']+4*row['is_returning']
        assert stream.read(1)==b''
    print(n,'distinct snapshots checked against raw station inventory')


if __name__=='__main__':
    check()
