"""Compare identical line IDs after check-paris-replay.py. Keep both estimands."""
import csv,json,sys,re
from pathlib import Path
root=Path(__file__).resolve().parents[1]
folder=Path(sys.argv[1])
previous=Path(sys.argv[2]) if len(sys.argv)>2 else root/'Build/ParisEvents/LorientSeason'
def rows(path):
    with path.open() as f:return list(csv.DictReader(f))
def buses(path):
    result=[r for r in rows(path/'observed-passengers.csv') if r['mode']=='bus']
    assert len(result)==len({r['id'] for r in result})==136
    return {r['id']:r for r in result}
old,new=buses(previous),buses(folder)
assert old.keys()==new.keys()
data=json.loads((root/'Assets/StreamingAssets/Regions/ParisBusDay.json').read_bytes())
agency={g['group']:g['agency'] for g in data['groups']}
scheduled={p['group'] for p in data['patterns']}
labels={}
log=(folder/'psg.log').read_text()
loads=rows(folder/'busloads.csv')
assert len(loads)==48
for game in '01':
    records=[r for r in rows(folder/'labels.csv') if r['match']==game]
    labels={r['id']:r for r in records}
    assert len(records)==len(labels)==len(agency) and labels.keys()==agency.keys()
    for r in records:
        assert int(r['boardings'])==int(r['labelled'])+int(r['unassigned'])
        assert min(int(r['labelled']),int(r['unassigned']))>=0
    board,exit_count=map(int,re.search(r'Bus day '+game+r' · (\d+) boarded · (\d+) alighted',log).groups())
    assert board==exit_count==sum(int(labels[k]['boardings']) for k in scheduled)
    hourly={int(r['hour']):int(r['aboard']) for r in loads if r['match']==game}
    assert set(hourly)==set(range(24)) and hourly[16]>0
    print('game',game,'peak sample',max(hourly.values()),'aboard at hour 16',hourly[16])
out=[]
for key,r in new.items():
    a=old[key];b=labels[key]
    assert a['observed']==r['observed'] and b['boardings']==r['sim']
    real=int(r['observed'])
    row=dict(id=key,name=r['name'],agency=agency[key],scheduled=int(key in scheduled),observed=real,
        previous=int(a['sim']),boardings=int(r['sim']),share=float(b['share']),labelled=int(b['labelled']),unassigned=int(b['unassigned']))
    for col in ('previous','boardings','labelled'):row[col+'_error']=row[col]-real
    out.append(row)
with (folder/'paired-buses.csv').open('w') as f:
    w=csv.DictWriter(f,fieldnames=list(out[0]));w.writeheader();w.writerows(out)
for group in [out,[r for r in out if r['share']<1],[r for r in out if r['share']==1]]:
    total=sum(r['observed'] for r in group)
    print('lines',len(group),'observed',total,'scheduled',sum(r['scheduled'] for r in group))
    for col in ('previous','boardings','labelled'):
        errors=[abs(r[col+'_error']) for r in group]
        print(col,sum(r[col] for r in group),'WAPE',round(100*sum(errors)/total,3),'% under 20 individually',
              sum(5*e<r['observed'] for e,r in zip(errors,group)),'improved',sum(e<abs(r['previous_error']) for e,r in zip(errors,group)))
