"""Check the cached Paris bus/road calibration without match-day daily records.

Run with uv run --with shapely python Tools/check-paris-mobility.py.
"""
import json
import statistics
import sys
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0,str(Path(__file__).resolve().parent/'Maps'))
import paris_mobility as model

source=model.read
def without_match(name):
    assert name!=model.MATCH
    rows=source(name)
    if name=='sd':
        return [r for r in rows if r['jour'][:10]!=model.MATCH]
    return rows

def check():
    asset=json.loads((model.OUT/'ParisMobility.json').read_bytes())
    model.meta=json.loads((model.OUT/'ParisFootfall.json').read_bytes())
    points,_,_=model.network()
    network=json.loads((model.CACHE/'connections.json').read_bytes())
    with patch.object(model,'read',without_match):
        for part in (model.roads(),model.surface(network,points)):
            for key,values in part.items():
                assert asset[key]==values,key
    lines=asset['lines']
    assert len({r['group'] for r in lines})==len(lines)
    assert all(.5<=r['bridge']<=1.5 and len(r['runs'])==len(r['base'])==120 for r in lines)
    # Independent boundary check. The last hour must use following-day midnight,
    # including dates where the first and last readings are very different.
    for hour,endings in [(0,['04-04','05-09','05-16']),(23,['04-05','05-10','05-17'])]:
        key='01' if hour==0 else '00'
        samples={}
        for date in endings:
            for r in source('2026-'+date):
                if r['t_1h'][11:13]!=key or r['etat_barre']!='Ouvert' or None in (r['q'],r['k']):continue
                p=r['geo_point_2d']
                if all(0<=v<=8176 for v in model.pos(p['lon'],p['lat'])):
                    samples.setdefault(int(r['iu_ac']),[]).append(r)
        checked=0
        for site in asset['counters']:
            rows=samples.get(site['id'],[])
            if len(rows)<2:continue
            assert site['baseline'][72+hour]==round(statistics.median(r['q'] for r in rows))
            assert site['occupancy'][72+hour]==round(statistics.median(r['k'] for r in rows),2)
            checked+=1
        assert checked>0
        print('Checked',checked,'road segments at hour',hour)
    print('Reproduced all bus and road inputs without match-day counts')

if __name__=='__main__':
    check()
