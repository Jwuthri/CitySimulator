"""Check the bundled Paris demand model and, optionally, the two player runs."""
import csv
import json
import struct
import sys
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
R=ROOT/'Assets/StreamingAssets/Regions'
routes=json.loads((R/'ParisRail.json').read_bytes())['routes']
expected=[(i,len(run['indices'])) for i,r in enumerate(routes) for run in r['runs']]
keys=set()
with (R/'ParisEntries.bin').open('rb') as f:
    def read(fmt):
        size=struct.calcsize('<'+fmt)
        return struct.unpack('<'+fmt,f.read(size))
    magic,hubs,n,count=read('IIII')
    assert magic==0x50454e31 and count==len(expected)==24
    for name in ('holidays','vacation'):
        dates=read('I'*read('I')[0])
        assert list(dates)==sorted(set(dates))
        assert 20270123 not in dates
        if name=='holidays':assert 20270101 in dates
    links=[]
    for k in range(n):
        l,a,b=read('BHH')
        assert l<len(routes) and max(a,b)<hubs and (l,a,b) not in keys
        keys.add((l,a,b))
        pairs=read('240B')
        assert all(board<=load for load,board in zip(pairs[::2],pairs[1::2]))
        links.append((l,pairs))
    assert {l for l,pairs in links if max(pairs)>0}==set(range(31))
    for route,stations in expected:
        l,visits=read('BB')
        assert l==route and visits==2*(stations-1)
        selected=[links[j] for j in read('H'*visits)]
        assert all(i==route for i,_ in selected)
        for d in range(5):
            assert any(sum(profile[48*d+40:48*d+48:2]) for _,profile in selected)
    assert not f.read(1)
with (R/'ParisRegion.bin').open('rb') as f:
    _,actual,trains,mask=read('IIII')
    assert hubs==actual and mask==1<<16
    for _ in range(hubs):
        x,z,nbytes,flag=read('iiHB')
        f.read(nbytes)
    for _ in range(trains):
        line,length=read('BH')
        path=[read('HiiB')[0] for j in range(length)]
        if line<31:assert all((line,a,b) in keys for a,b in zip(path,path[1:]))
print(f'Validated {n} directed links, {len(expected)} central patterns and five evening profiles.')

if len(sys.argv)>1:
    folder=Path(sys.argv[1])
    log=(folder/'psg.log').read_text()
    assert log.count('PSG entry profile · 2027-01-23 · category 2')==2
    assert 'PSG report finished' in log and 'Exception:' not in log
    def rows(file):
        with (folder/file).open() as stream:return list(csv.DictReader(stream))
    audit=rows('lines.csv')
    assert len(audit)==2*72*count
    services={}
    for r in audit:
        k=int(r['match']),int(r['minute']),int(r['pattern'])
        assert k not in services and 0<=int(r['aboard'])<=int(r['capacity']) and int(r['waiting'])>=0
        services[k]=r
    for slot in range(6,6+count):
        assert int(services[0,1230,slot]['aboard'])>0
    report={(int(r['match']),int(r['minute'])):r for r in rows('match.csv')}
    for m in range(1080,1440,5):
        a,b=report[0,m],report[1,m]
        for run in (0,1):
            for code in ['M9','M10']:
                expected_load=sum(int(services[run,m,i]['aboard']) for i in range(6,6+count) if services[run,m,i]['route']==code)
                assert int(report[run,m][code.lower()])==expected_load>0
        if m<=1095:
            # At 18:15 the first fans can queue for the next departure.
            assert all(a[k]==b[k] for k in a if k!='match' and not (m==1095 and k.startswith('waiting')))
            for i in range(6,6+count):
                assert services[0,m,i]['aboard']==services[1,m,i]['aboard']
        if m in (1230,1305,1375):
            for field in ('m9','m10','mean'):assert float(b[field])>float(a[field])
    print('Matched all 144 snapshots, all 24 central patterns occupied at 20:30 and no capacity overruns.')
