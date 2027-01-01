"""Matched original vs updated PSG–Lorient player runs. Run check-paris-replay.py first."""
import csv
import json
import statistics as st
import sys
from pathlib import Path

root=Path(__file__).resolve().parents[1]
raw=root/'Build/inputs/ParisMobility'
old=root/'Build/ParisEvents/Lorient'
new=Path(sys.argv[1]) if len(sys.argv)>1 else root/'Build/ParisEvents/LorientCalibrated'

def index(folder,name,*fields):
    with (folder/(name+'.csv')).open() as f:
        rows=list(csv.DictReader(f))
    result={tuple(r[k] for k in fields):r for r in rows}
    assert len(result)==len(rows)
    return result

def save(name,rows):
    with (new/(name+'.csv')).open('w') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]))
        w.writeheader()
        w.writerows(rows)

def match(name,*fields):
    a,b=[index(folder,name,*fields) for folder in (old,new)]
    assert a.keys()==b.keys(),name
    for key,r in b.items():
        assert a[key]['observed']==r['observed']
        r['before']=a[key]['sim']
    return list(b.values())

def score(rows,percentage=True):
    actual=sum(float(r['observed']) for r in rows)
    scale=100/actual if percentage else 1/len(rows)
    result={'n':len(rows),'unit':'WAPE %' if percentage else 'MAE points'}
    def error(r,key):
        return abs(float(r[key])-float(r['observed']))
    for key in ('before','sim','normal'):
        result[key]=round(scale*sum(error(r,key) for r in rows),4)
    result['closer']=sum(error(r,'sim')<error(r,'before') for r in rows)
    result['farther']=sum(error(r,'sim')>error(r,'before') for r in rows)
    if percentage:
        result['totals']={k:sum(int(r[k]) for r in rows) for k in ('before','sim','normal','observed')}
    result['relativeErrorReduction']=round(100*(1-result['sim']/result['before']),2) if result['before'] else None
    return result

# The original player used the median April Saturday occupancy unchanged
# during events. Reconstruct this input, which the old CSV did not log.
saturdays={}
for day in ('04','11','18','25'):
    for r in json.loads((raw/('2026-04-'+day+'.raw')).read_bytes()):
        # Arc 1067 changed coordinates in April. Apply the original map bounds
        # to each record before grouping, even when its arc ID is unchanged.
        geo=r['geo_point_2d']
        x=round(4088+(geo['lon']-2.326)*73240)
        z=round(4088+(geo['lat']-48.859)*111319.49)
        if not (0<=x<=8176 and 0<=z<=8176):continue
        if r['etat_barre']=='Ouvert' and r['q'] is not None and r['k'] is not None:
            key=(r['iu_ac'],str(int(r['t_1h'][11:13])))
            saturdays.setdefault(key,[]).append(r['k'])
# Score the original player's unmodified hourly predictions against corrected
# local intervals. Retain only shared arcs. This drops a newly eligible arc.
original=index(old,'roads','match','arc','hour')
def shared(name):
    return {key:r for key,r in index(new,name,'arc','hour').items() if ('1',*key) in original}
loops=shared('observed-occupancy')
archived=index(new,'original-occupancy','arc','hour') if (new/'original-occupancy.csv').exists() else None
for key,r in loops.items():
    r['before']=round(st.median(saturdays[key]),2)
    if archived:assert r['before']==float(archived[key]['occupancy'])
roads=list(shared('observed-roads').values())
for r in roads:
    r['before']=original['1',r['arc'],r['hour']]['vehicles']
assert set(loops)=={(r['arc'],r['hour']) for r in roads}
passengers=match('observed-passengers','mode','id')
assert len({r['arc'] for r in roads})==34 and len(roads)==746 and len(passengers)==144
assert len([r for r in roads if 14<=int(r['hour'])<20])==204
save('paired-occupancy',list(loops.values()))
save('paired-roads',roads)
save('paired-passengers',passengers)
scores={}
for mode in ('bus','tram','metro'):
    scores[mode]=score([r for r in passengers if r['mode']==mode])
# Additional diagnostic, defined solely by availability on other Saturdays.
# It never changes the all-line score or assigns unlabelled validations.
dates=('2026-04-04','2026-05-09','2026-05-16')
presence={d:set() for d in dates}
for row in json.loads((raw/'sd.raw').read_bytes()):
    day=row['jour'][:10]
    if day in presence:presence[day].add(row['id_groupoflines'])
common=set.intersection(*presence.values())
for present in (True,False):
    group=[r for r in passengers if r['mode']=='bus' and (r['id'] in common)==present]
    scores['busContinuous' if present else 'busGaps']=score(group)
for label,items in [('road',roads),('occupancy',list(loops.values()))]:
    scores[label]=score(items,label=='road')
    scores[label+'Window']=score([r for r in items if 14<=int(r['hour'])<20],label=='road')
for k,v in scores.items():print(k,v)
a,b=[index(folder,'match','match','minute') for folder in (old,new)]
assert a.keys()==b.keys() and len(a)==576
series=[]
for key,r in b.items():
    assert r['cells']==a[key]['cells']=='816'
    series.append(dict(match=key[0],minute=key[1],before=a[key]['mean'],after=r['mean'],
                       slowBefore=a[key]['slow'],slowAfter=r['slow']))
save('paired-city',series)
(new/'paired.json').write_text(json.dumps(scores,indent=2))
