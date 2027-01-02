"""Offline source, schedule and synthetic walking checks for central Paris."""
import collections
import datetime as dt
import json
import math
import sys
sys.dont_write_bytecode = True
from Maps.paris_cooling import OUTPUT, PARKS, WATER, central, contains, hours, period


def world(site):
    radius = 6378137*math.cos(math.radians(48.859))
    def merc(a):
        return math.log(math.tan(math.radians(90+a)/2))
    return (4088+radius*math.radians(site['lon']-2.326),
            4088+radius*(merc(site['lat'])-merc(48.859)))


def evening(sites, policy):
    # Independent brute-force assignment on a uniform 256-person-per-cell fixture.
    opened = {}
    for i, s in enumerate(sites):
        if not s['available']:
            continue
        if s['tap']:
            if s['gate'] >= 0:
                if s['gate'] not in opened:
                    continue
            elif s['restricted']:
                continue
        elif not s['always']:
            a,b,c,d = s['hours'][20:24]  # Saturday
            if d:
                a,b = c,d
            if policy and b:
                b = max(b,1440 if s['extended'] else min(1320,b+180))
            if not a <= 1140 < b:
                continue
        opened[i] = world(s)
    loads = collections.Counter()
    walks = []
    for x in range(64,8192,128):
        for z in range(64,8192,128):
            distance, i = min((math.dist((x,z),p)*1.2,i) for i,p in opened.items())
            if distance < 540:
                walks.append((i,distance))
                loads[i] += 256*.12*10/15
    relief = 0
    for i, distance in walks:
        capacity, benefit = ((120,.68) if policy else (60,.48)) if sites[i]['tap'] else (240,.72)
        relief += benefit*(1-distance/900)*min(1,capacity/loads[i])
    return len(opened),len(walks),relief/4096


def main():
    doc = json.loads(OUTPUT.read_text())
    assert doc['version']==1 and doc['license']=='ODbL 1.0'
    assert [r['dataset'] for r in doc['sources']]==[PARKS,WATER]
    for r in doc['sources']:
        assert dt.datetime.fromisoformat(r['modified']).date() <= dt.date.fromisoformat(doc['captured'])
        assert r['publisher'] and len(bytes.fromhex(r['sha256']))==32
    assert hours('08h30 - 12h30 / 14h00 - 17h00')==[510,750,840,1020]
    assert hours('00:00 - 23:59')==[0,1440,0,0] and hours('-')==[0]*4
    assert period('du 25/10/26 au 28/02/27')==(20261025,20270228)
    box = (0,4,0,4,[[(0,0),(4,0),(4,4),(0,4)],[(1,1),(1,3),(3,3),(3,1)]])
    assert contains(box,.5,.5) and not contains(box,2,2)
    sites = doc['sites']
    taps = [s for s in sites if s['tap']]
    assert len(sites)-len(taps)>=200 and len(taps)>=300
    assert len(set(t['id'] for t in taps))==len(taps)
    assert any(not t['available'] for t in taps) and any(t['gate']>=0 for t in taps)
    for i,s in enumerate(sites):
        assert s['name'].strip() and central(s['lat'],s['lon'])
        if s['gate']!=-1:
            assert s['tap'] and 0<=s['gate']<i and not sites[s['gate']]['tap']
        if not s['tap']:
            assert len(s['hours'])==28 and s['available']
            for a,b in zip(s['hours'][::2],s['hours'][1::2]):
                assert a==b==0 or 0<=a<b<=1440
    baseline,extended = evening(sites,False),evening(sites,True)
    assert all(a<b for a,b in zip(baseline,extended)) and 0<baseline[2]<extended[2]<1
    print(doc['captured'],len(sites),'sites,',len(taps),'taps,',sum(t['available'] for t in taps),'available')
    print('Saturday 19h synthetic open, cells reached, relief:',baseline,'=>',extended)


if __name__=='__main__':
    main()
