"""Import normalized operator exports into the playable ParisBusDay asset."""
import csv
import datetime as dt
import statistics
from collections import defaultdict

MATCH=dt.date(2026,5,2)

def fit(data,lines,folder):
    def records(name):
        path=folder/name
        if not path.exists():return
        with path.open(encoding='utf-8-sig') as f:
            for r in csv.DictReader(f):
                day=dt.date.fromisoformat(r['date'])
                if not r['source'].strip():raise ValueError('Missing operator provenance')
                if day>=MATCH or day.weekday()!=5:continue
                if r['group'] not in lines:raise ValueError('Unknown bus group')
                yield day,r

    # Only whole-line complete days. Keep weekends with missing service
    # distinct from incomplete counter coverage.
    counts=defaultdict(dict)
    for day,r in records('apc.csv'):
        if r['complete']!='1':continue
        by_day=counts[r['group']]
        n=int(r['boardings'])
        if n<0 or day in by_day:raise ValueError('Invalid or duplicate APC day')
        by_day[day]=n
    measured=0
    for g in data['groups']:
        key=g['group']
        daily=counts[key]
        base=sum(lines[key]['base'][72:96])
        if len(daily)>=3 and base>0:
            g['saturday']=round(statistics.median(daily.values())/base,5)
            measured+=1

    # Matched vehicle fixes at departure and next arrival exclude dwell.
    # Only accept unique adjacent stops in the indicated direction.
    segments=defaultdict(list)
    seen=set()
    for day,r in records('avl.csv'):
        group=r['group']
        direction=int(r['direction'])
        if direction not in (0,1):raise ValueError('Invalid direction')
        points=tuple(int(r[k]) for k in ('x','z','next_x','next_z'))
        run=r['trip'].strip()
        key=(group,direction,points)
        identity=(day,run,key)
        if not run or identity in seen:raise ValueError('Invalid or duplicate AVL segment')
        seen.add(identity)
        elapsed=int(r['arrival_s'])-int(r['departure_s'])
        if int(r['departure_s'])<0 or not 12<=elapsed<=1800:raise ValueError('Invalid travel time')
        segments[key].append(elapsed)
    applied=set()
    for p in data['patterns']:
        old=p['offset']
        revised=[0]
        for i in range(len(old)-1):
            k=(p['group'],p['direction'],tuple(p['xy'][2*i:2*i+4]))
            seconds=old[i+1]-old[i]
            if len(segments.get(k,()))>=3:
                # DispatchSurface subtracts 12s before applying simulated dwell.
                seconds=round(statistics.median(segments[k]))+12
                applied.add(k)
            revised.append(revised[-1]+seconds)
        p['offset']=revised
    if any(len(v)>=3 and k not in applied for k,v in segments.items()):
        raise ValueError('Unmatched AVL stop pair')
    return measured,len(applied)
