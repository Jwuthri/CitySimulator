"""Compile service-day bus runs and independently estimate label retention."""
import math,csv,io,json,statistics as st,zipfile,collections as co,sys
from pathlib import Path
from urllib.request import urlopen
from urllib.parse import urlencode
from shapely import STRtree,Point,LineString
from paris_ridership import ROOT,OUT
CACHE=ROOT/'Build/inputs/ParisBus'
BASE='https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/'
ARCHIVE='https://transport-data-gouv-fr-resource-history-prod.cellar-c2.services.clever-cloud.com/80921/80921.20260430.181555.191574.zip'
SWITCH={'1095':'543','1096':'541','1094':'544'}
TEST={'2026-05-02','2026-05-10','2026-12-12'}
def fetch():
    CACHE.mkdir(exist_ok=True,parents=True)
    def get(name,url,**query):
        path=CACHE/name
        if path.exists():return
        with urlopen(url+('?'+urlencode(query) if query else ''),timeout=200) as f:b=f.read()
        if name!='may.zip':json.loads(b)
        path.write_bytes(b)
    get('may.zip',ARCHIVE)
    get('lanes',BASE+'amenagements-bus-en-ile-de-france/exports/geojson')
    for name,period,fields in [('q1','1er','id_groupoflines,jour'),('operators','2eme','jour,code_stif_trns,code_stif_res')]:
        get(name,BASE+'validations-reseau-surface-nombre-validations-par-jour-'+period+'-trimestre/exports/json',
            select=fields+',sum(nb_vald) as n',group_by=fields,**({'where':"id_groupoflines = 'A00000'"} if name=='operators' else {}))
def read(name):return json.loads((CACHE/name).read_bytes())
def point(x,y,*_):return round(4088+(float(x)-2.326)*73240),round(4088+(float(y)-48.859)*111319.49)
def seconds(t):
    h,m,s=map(int,t.split(':'))
    return h*3600+m*60+s
def schedule(groups,lines):
    z=zipfile.ZipFile(CACHE/'may.zip')
    def rows(k):return csv.DictReader(io.TextIOWrapper(z.open(k+'.txt'),encoding='utf-8-sig'))
    routes={r['route_id']:(groups.get(r['route_id'][5:]),r['agency_id'][5:]) for r in rows('routes') if r['route_type']=='3'}
    agencies={g:a for g,a in routes.values() if g}
    stops={r['stop_id'].encode():point(r['stop_lon'],r['stop_lat']) for r in rows('stops') if r['stop_lat'] and r['stop_lon']}
    days=[set(),set()]
    for i,(date,dow) in enumerate([('20260501','friday'),('20260502','saturday')]):
        days[i]={r['service_id'] for r in rows('calendar') if r[dow]=='1' and r['start_date']<=date<=r['end_date']}
        for r in rows('calendar_dates'):
            if r['date']==date:(days[i].add if r['exception_type']=='1' else days[i].discard)(r['service_id'])
    trips={}
    for r in rows('trips'):
        g=routes.get(r['route_id'],(None,None))[0]
        if g in lines and r['service_id'] in days[0]|days[1]:
            trips[r['trip_id'].encode()]=(g,int(r['direction_id'] or 0),r['service_id'])
    patterns=co.defaultdict(list)
    prev=None
    def finish():
        if not info or len(seq)<2:return
        g,d,service=info
        dep=seq[0][1];i=0 if dep>=86400 else 1
        if service not in days[i] or dep>=172800:return
        key=(g,d,tuple(s for s,t in seq))
        patterns[key].append((dep%86400,[t-dep for s,t in seq]))
    with z.open('stop_times.txt') as f:
        info=None
        for raw in f:
            k=raw.partition(b',')[0]
            if k!=prev:
                finish();info=trips.get(k);prev=k;seq=[]
            if not info:continue
            r=raw.split(b',',6)
            if r[5] in stops and r[2]:seq.append((r[5],seconds(r[2].decode())))
        finish()
    lanes=[]
    for f in read('lanes')['features']:
        geom=f['geometry']
        if geom and geom['type']=='LineString':
            lanes.append(LineString([point(*p) for p in geom['coordinates']]))
    tree=STRtree(lanes)
    result=[]
    for (g,d,path),runs in sorted(patterns.items()):
        xy=[stops[p] for p in path]
        times=[round(st.median(a)) for a in zip(*(t for _,t in runs))]
        lane=[]
        for a,b in zip(xy,xy[1:]):
            segment=LineString([a,b])
            lane.append(sum(bool(len(tree.query(segment.interpolate(k/4,normalized=True),predicate='dwithin',distance=28))) for k in (1,2,3)))
        result.append(dict(group=g,direction=d,xy=[v for p in xy for v in p],lane=lane,offset=times,
            departures=sorted(t for t,_ in runs)))
    return agencies,result
def calibration(agencies,lines):
    records=co.defaultdict(co.Counter);unknown=co.Counter()
    for row in read('q1')+read('../ParisMobility/sd.raw'):
        day=row['jour'][:10]
        if day not in TEST:records[row['id_groupoflines']][day]+=row['n'] or 0
    for row in read('operators'):
        day=row['jour'][:10]
        if day not in TEST:unknown[row['code_stif_trns'],day]+=row['n'] or 0
    # Interpolate the share of validations still published by group at handover.
    # Includes all mapped routes in each concession, even outside the game.
    retention={}
    for agency,code in SWITCH.items():
        ratios=[]
        for day in ('2026-05-01','2026-05-03'):
            named=sum(records[g][day] for g,a in agencies.items() if a==agency)
            assert unknown[code,day]>0 and named>0
            ratios.append(named/(named+unknown[code,day]))
        # Attrition of legacy labels is multiplicative. Interpolate on a
        # log scale between the preceding and following service days.
        retention[agency]=round(math.sqrt(ratios[0]*ratios[1]),5)
        print(agency,ratios,retention[agency])
    import datetime
    result=[]
    for g,line in lines.items():
        agency=agencies.get(g,'')
        # Robust Saturday prior, bounded to avoid changing service in response to a reporting gap.
        sats=[v for k,v in records[g].items() if k<'2026-05-01' and datetime.date.fromisoformat(k).weekday()==5]
        base=sum(line['base'][72:96])
        scale=1 if not sats or base<1 else max(.8,min(1.15,st.median(sats)/base))
        result.append(dict(group=g,agency=agency,ratio=retention.get(agency,1),saturday=round(.75+.25*scale,5)))
    return result
def main():
    if '--fetch' in sys.argv:fetch()
    lines={l['group']:l for l in json.loads((OUT/'ParisMobility.json').read_bytes())['lines'] if not l['tram']}
    groups={r['id_line']:r['id_groupoflines'] for r in read('../ParisMobility/groups.raw')}
    agencies,patterns=schedule(groups,lines)
    data=dict(patterns=patterns,groups=calibration(agencies,lines))
    if "--observations" in sys.argv:
        from paris_bus_observations import fit
        coverage=fit(data,lines,CACHE)
        if not any(coverage):raise ValueError("No eligible APC days or GPS segments")
        print("Measured groups and segments",coverage)
    print('groups',len(set(p['group'] for p in patterns)),'patterns',len(patterns),'trips',sum(len(p['departures']) for p in patterns))
    assert len(patterns)>200
    (OUT/'ParisBusDay.json').write_text(json.dumps(data,separators=(',',':')))
if __name__=='__main__':main()
