"""Index GTFS trips serving central Paris. Rebuild after swapping idf.zip."""
import csv,io,json,zipfile,collections as co,datetime as dt
from paris_instruments import DATES,ROOT,RAIL
from paris_ridership import network
CACHE=ROOT/'Build/inputs/ParisMobility'
def compile_connections():
    z=zipfile.ZipFile(RAIL/'idf.zip')
    def rows(name):
        return csv.DictReader(io.TextIOWrapper(z.open(name+'.txt'),encoding='utf-8-sig'))
    points,ids,_=network()
    hubs={'IDFM:'+str(k):i for i,k in enumerate(ids)}
    stops={r['stop_id']:r for r in rows('stops')}
    rail_stops=json.loads((RAIL/'calls-20270108.json').read_bytes())[1]
    rail={k:hubs[s['parent_station']] for k,s in stops.items() if s['parent_station'] in hubs and k in rail_stops}
    print('rail stops',len(rail),flush=True)
    groups={r['id_line']:r['id_groupoflines'] for r in json.loads((CACHE/'groups.raw').read_bytes())}
    eligible={r['route_id']:[groups[r['route_id'][5:]],r['route_short_name'],int(r['route_type']=='0')]
              for r in rows('routes') if r['route_type'] in ('3','0') and r['route_id'][5:] in groups}
    days=co.defaultdict(set)
    for r in rows('calendar'):
        for i,date in enumerate(DATES):
            dow=dt.datetime.strptime(date,'%Y%m%d').strftime('%A').lower()
            if r[dow]=='1' and r['start_date']<=date<=r['end_date']:days[r['service_id']].add(i)
    for r in rows('calendar_dates'):
        if r['date'] in DATES:
            d=days[r['service_id']]
            (d.add if r['exception_type']=='1' else d.discard)(DATES.index(r['date']))
    trips={r['trip_id'].encode():(r['route_id'],tuple(sorted(days[r['service_id']])),r['direction_id'])
           for r in rows('trips') if r['route_id'] in eligible and days[r['service_id']]}
    # Read the stop sequence once per trip. Keep the most frequent pattern per
    # direction and actual service volume, including short workings.
    counts=co.defaultdict(co.Counter)
    times=co.defaultdict(lambda:[0]*120)
    central={s.encode() for s,v in stops.items() if v['stop_lon'] and 2.21<float(v['stop_lon'])<2.45 and 48.798<float(v['stop_lat'])<48.929}
    with z.open('stop_times.txt') as f:
        prev=None
        def emit():
            if not info or len(seq)<2 or central.isdisjoint(seq):return
            k,ds,direction=info
            counts[k,direction][tuple(seq)]+=len(ds)
            for d in ds:times[k][d*24+hr]+=1
        info=None
        for raw in f:
            key=raw.partition(b',')[0]
            if key!=prev:
                emit();info=trips.get(key);seq=[];prev=key
            if not info:continue
            row=raw.split(b',',6)
            if not seq and not row[2]:info=None;continue
            if not seq:hr=int(row[2].split(b':')[0])%24
            seq.append(row[5])
        emit()
    paths=[]
    used=set()
    for (r,d),v in sorted(counts.items()):
        path=[a.decode() for a in v.most_common(1)[0][0]]
        paths.append([r,path]);used.update(path)
    transfers=co.defaultdict(dict)
    for r in rows('transfers'):
        a,b=r['from_stop_id'],r['to_stop_id']
        if a not in rail or b not in used and b not in rail:continue
        m=int(r['min_transfer_time'])
        if m>0:transfers[rail[a]][b]=min(m,transfers[rail[a]].get(b,99999))
    access=co.defaultdict(list)
    for r in rows('pathways'):
        h=rail.get(r['to_stop_id'],rail.get(r['from_stop_id']))
        if h is not None and r['traversal_time']:access[h].append(int(r['traversal_time']))
    data=dict(paths=paths,lines={r:eligible[r]+[times[r]] for r in times},rail=rail,transfers=transfers,access=access,
              stops={k:[float(stops[k]['stop_lon']),float(stops[k]['stop_lat'])] for k in sorted(used)})
    (CACHE/'connections.json').write_text(json.dumps(data))
    print(len(paths),len(times),len(used),len(transfers),len(access))
if __name__=='__main__':compile_connections()
