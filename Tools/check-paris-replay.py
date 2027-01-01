"""Score the signed player's -psgShow -psgLorient run against separate raw counts."""
import csv,json,sys
from datetime import date as calendar_date,datetime,timedelta
from pathlib import Path
from collections import Counter
root=Path(__file__).resolve().parents[1]
raw=root/'Build/inputs/ParisMobility'
folder=Path(sys.argv[1]) if len(sys.argv)>1 else root/'Build/ParisEvents/Lorient'
date='2026-05-02'
log=(folder/'psg.log').read_text()
assert log.count('PSG entry profile · '+date+' · category 3')==2
assert 'PSG report finished' in log and 'Exception:' not in log
assert '1020 to 1135' in log and log.count('PSG passenger clock')==2
def rows(name):
    with (folder/(name+'.csv')).open() as f:return list(csv.DictReader(f))
def data(file):return json.loads(file.read_bytes())
def write(name,rows):
    with (folder/(name+'.csv')).open('w') as f:
        writer=csv.DictWriter(f,fieldnames=list(rows[0]))
        writer.writeheader();writer.writerows(rows)
observed={str(int(row['id_zdc'])):round(row['entries']) for row in data(raw.parent/'ParisHistory/daily.json')
    if row['id_zdc'] and row['jour'][:10]==date and row['entries']!=None}
previous=(calendar_date.fromisoformat(date)-timedelta(days=7)).isoformat()
total=Counter()
prior=Counter()
for row in data(raw/'sd.raw'):
    if row['jour'][:10]==date:total[row['id_groupoflines']]+=row['n'] or 0
    if row['jour'][:10]==previous:prior[row['id_groupoflines']]+=row['n'] or 0
observed.update(total)
daily=rows('daily')
# Report gaps without discarding unusually low counts or assigning unknown trips.
coverage=[]
for r in daily:
    if r['match']!='1' or r['mode']=='metro':continue
    key=r['id']
    coverage.append(dict(mode=r['mode'],name=r['name'],id=key,
                         previousSaturday=prior.get(key),matchSaturday=total.get(key)))
coverage.append(dict(mode='regional',name='LIGNE NON DEFINIE',id='A00000',
                     previousSaturday=prior.get('A00000'),matchSaturday=total.get('A00000')))
write('surface-coverage',coverage)
normal={r['id']:int(r['entries']) for r in daily if r['match']=='0'}
compare=[]
for r in daily:
    if r['match']!='1' or r['id'] not in observed:continue
    key=r['id'];value=int(r['entries']);real=observed[key]
    compare.append(dict(mode=r['mode'],name=r['name'],id=key,normal=normal[key],sim=value,observed=real,error=value-real,transfers=int(r['transfers'])))
assert len(set(r['id'] for r in compare))==len(compare)
write('observed-passengers',compare)
# t_1h timestamps the last instant of a reporting interval. Include the
# following midnight and exclude the hour ending at the start of match day.
sensors={}
for offset in (0,1):
    iso=(calendar_date.fromisoformat(date)+timedelta(days=offset)).isoformat()
    for r in data(raw/(iso+'.raw')):
        interval=datetime.fromisoformat(r['t_1h'])-timedelta(hours=1)
        if interval.date().isoformat()!=date:continue
        if r['etat_barre']!='Ouvert' or r['q'] is None or r['k'] is None:continue
        key=r['iu_ac'],interval.hour
        assert key not in sensors
        sensors[key]=r
base={(r['arc'],int(r['hour'])):r for r in rows('roads') if r['match']=='0'}
roads=[];loops=[]
for r in rows('roads'):
    key=r['arc'],int(r['hour'])
    if r['match']!='1' or key not in sensors or key not in base:continue
    actual=sensors[key];v=int(r['vehicles']);real=round(actual['q'])
    roads.append(dict(arc=key[0],name=actual['libelle'],hour=key[1],normal=int(base[key]['vehicles']),sim=v,observed=real,error=v-real))
    if 'occupancy' in r:
        k=float(r['occupancy'])
        assert 0<=k<=100
        loops.append(dict(arc=key[0],name=actual['libelle'],hour=key[1],normal=float(base[key]['occupancy']),
                          sim=k,observed=actual['k'],error=round(k-actual['k'],5)))
assert len(roads)==len(set((r['arc'],r['hour']) for r in roads)) and len(roads)>360
write('observed-roads',roads)
def score(rows):
    n=len(rows)
    sim,real,normal=[sum(r[k] for r in rows) for k in ('sim','observed','normal')]
    delta=sum(abs(r['error']) for r in rows)
    baseline=sum(abs(r['normal']-r['observed']) for r in rows)
    return dict(n=n,normal=normal,sim=sim,actual=real,bias=round(100*(sim-real)/real,2),
                mae=round(delta/n,2),wape=round(100*delta/real,2),baselineWape=round(100*baseline/real,2))
summary={m:score([r for r in compare if r['mode']==m]) for m in ('metro','bus','tram')}
summary['road']=score(roads)
summary['gameRoad']=score([r for r in roads if 14<=r['hour']<=19])
summary['hour']=[score([r for r in roads if r['hour']==h]) for h in range(24)]
summary['sensors']=len(set(r['arc'] for r in roads))
if loops:
    assert len(loops)==len(roads)
    write('observed-occupancy',loops)
    for label,records in [('occupancy',loops),('gameOccupancy',[r for r in loops if 14<=r['hour']<=19])]:
        summary[label]=dict(n=len(records),maePoints=round(sum(abs(r['error']) for r in records)/len(records),4),
            baselineMaePoints=round(sum(abs(r['normal']-r['observed']) for r in records)/len(records),4))
summary['surfaceCoverage']={}
for mode in ('bus','tram'):
    items=[r for r in coverage if r['mode']==mode]
    matched=sum(r['matchSaturday'] is not None for r in items)
    assert matched==summary[mode]['n']
    summary['surfaceCoverage'][mode]=dict(modeled=len(items),matched=matched)
summary['surfaceCoverage']['regionalUnassigned']={previous:prior.get('A00000'),date:total.get('A00000')}
for k,v in summary.items():
    if k!='hour':print(k,v)
print('Selected lines',[(r['name'],r['normal'],r['sim'],r['observed']) for r in compare if r['mode']=='metro' or r['name'] in ('22','52','62','72','T3a')])
samples={(int(r['match']),int(r['minute'])):r for r in rows('match')}
assert len(samples)==2*288
audit=rows('lines')
assert len(audit)==len(samples)*24
assert all(0<=int(r['aboard'])<=int(r['capacity']) and 0<=int(r['leftBehind'])<=int(r['waiting']) for r in audit)
assert all(samples[0,0][field]==samples[1,0][field] for field in ('m9','m10','mean'))
for m in [1005,1080,1150]:
    a,b=samples[0,m],samples[1,m]
    print(m,[(k,a[k],b[k]) for k in ['m9','m10','mean','pickups10']])
    if m!=1080:
        assert all(float(b[k])>float(a[k]) for k in ('m9','m10','mean'))
assert any(r['sim']!=r['normal'] for r in roads)
assert any(r['sim']!=r['normal'] for r in compare if r['mode']=='bus')
assert all(r['sim']>r['normal'] for r in compare if r['mode']=='metro')
assert len([r for r in compare if r['mode']=='metro'])==3
assert sum(r['transfers'] for r in compare)>0
(folder/'comparison.json').write_text(json.dumps(summary,indent=2))
print('Checked 576 paired city snapshots, including',len(audit),'service records')
