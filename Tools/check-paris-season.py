"""Rebuild season data in memory, test holdout isolation and optionally check the player."""
import csv,json,sys,re
from pathlib import Path
from unittest.mock import patch
sys.path.insert(0,str(Path(__file__).resolve().parent/'Maps'))
import paris_season as model

def read(path):return json.loads(path.read_bytes())
data=read(model.OUT/'ParisSeason.json')
demand=read(model.OUT/'ParisMobility.json')
model.fixtures_cache=model.fixtures()
assert data['days']==model.weather()
assert all(len(d['stress'])==24 and all(0<=n<=1 for n in d['stress']) for d in data['days'])
assert data['works']==model.works()
assert data['sites']==model.fit(demand)
assert data['buses']==model.bus(demand)
assert len(set((x['day'],x['id']) for x in data['sites']))==len(data['sites'])
assert len({b['group'] for b in data['buses']})==len(data['buses'])
original=model.observations
raw=model.read

def changed(d,ids):
    rows=original(d,ids)
    if d in model.TEST:return {k:(12345,90) for k in rows}
    return rows

def removed(k):
    rows=raw(k)
    if k=='../ParisMobility/sd.raw':return [r for r in rows if r['jour'][:10] not in model.TEST]
    return rows

# A synthetic perturbation of every test counter must leave every fitted site
# unchanged. Suppress writes so a test can never replace the published audit.
with patch.object(model,'observations',changed),patch.object(model,'read',removed),patch.object(Path,'write_text'),patch('builtins.print'):
    assert model.fit(demand)==data['sites']
    assert model.bus(demand)==data['buses']
print('Season calibration independent of held-out flows, detector occupancy and bus totals')
if len(sys.argv)>1:
    folder=Path(sys.argv[1])
    previous=folder.parent/'LorientCalibrated'
    log=(folder/'psg.log').read_text()
    assert 'PSG report finished' in log and 'Exception:' not in log
    assert len(re.findall(r'Season replay · [1-9]\d* works · 3 rail restrictions',log))==2
    def index(directory,name):
        with (directory/('observed-'+name+'.csv')).open() as f:
            return {(r.get('id',r.get('arc')),r.get('hour')):r for r in csv.DictReader(f)}
    results={}
    for scope in ('passengers','roads','occupancy'):
        a=index(previous,scope);b=index(folder,scope)
        assert a.keys()==b.keys()
        assert all(row['observed']==b[k]['observed'] for k,row in a.items())
        for group in (('bus','metro','tram') if scope=='passengers' else ('day','fixture')):
            keys=[k for k,r in a.items() if r.get('mode',group)==group and (group!='fixture' or 14<=int(r['hour'])<20)]
            denom=len(keys) if scope=='occupancy' else sum(float(a[k]['observed']) for k in keys)/100
            stat={label:round(sum(abs(float(table[k]['error'])) for k in keys)/denom,4) for label,table in [('previous',a),('current',b)]}
            stat['n']=len(keys)
            stat['changed']=sum(a[k]['sim']!=b[k]['sim'] for k in keys)
            if group=='bus' or scope!='passengers':assert stat['changed']>0
            results[scope+'-'+group]=stat
    print(results)
    (folder/'comparison-season.json').write_text(json.dumps(results,indent=2))
