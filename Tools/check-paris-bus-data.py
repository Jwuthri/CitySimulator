"""Check service inventory and refit with every held-out observation removed."""
import sys,json
from pathlib import Path
from unittest.mock import patch
sys.path.insert(0,str(Path(__file__).resolve().parent/'Maps'))
import paris_bus as model
data=json.loads((model.OUT/'ParisBusDay.json').read_bytes())
lines={l['group']:l for l in json.loads((model.OUT/'ParisMobility.json').read_bytes())['lines'] if not l['tram']}
agencies,patterns=model.schedule({r['id_line']:r['id_groupoflines'] for r in model.read('../ParisMobility/groups.raw')},lines)

for p in patterns:
    assert len(p['offset'])==len(p['lane'])+1==len(p['xy'])//2
    assert p['offset']==sorted(p['offset']) and p['offset'][0]==0
    assert p['departures']==sorted(p['departures']) and 0<=min(p['departures'])<=max(p['departures'])<86400
    assert all(0<=v<=3 for v in p['lane'])
read=model.read
def removed(k):
    return [r for r in read(k) if r['jour'][:10] not in model.TEST]
with patch.object(model,'read',removed):
    rebuilt=dict(groups=model.calibration(agencies,lines),patterns=patterns)
if '--observations' in sys.argv:
    from paris_bus_observations import fit
    assert any(fit(rebuilt,lines,model.CACHE))
assert data==rebuilt
print('Missing groups',set(lines)-{p['group'] for p in patterns})
print('Trips',sum(len(p['departures']) for p in patterns),'calls',sum(len(p['departures'])*len(p['offset']) for p in patterns))
