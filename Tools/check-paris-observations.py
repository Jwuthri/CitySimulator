"""Exercise the observation importer on temporary fixtures only."""
from pathlib import Path
from tempfile import TemporaryDirectory
from Maps.paris_bus_observations import fit

with TemporaryDirectory() as folder:
    d=Path(folder)
    lines={'A':dict(base=[1]*120)}
    data=dict(groups=[dict(group='A',saturday=1)],patterns=[
        dict(group='A',direction=0,xy=[1,2,3,4,5,6],offset=[0,30,70])])
    assert fit(data,lines,d)==(0,0)
    days=['2026-04-11','2026-04-18','2026-04-25','2026-05-02']
    (d/'apc.csv').write_text('date,source,group,complete,boardings\n'+
        ''.join(f'{day},fixture,A,1,{n}\n' for day,n in zip(days,[24,48,72,999])))
    (d/'avl.csv').write_text('date,source,group,direction,trip,x,z,next_x,next_z,departure_s,arrival_s\n'+
        ''.join(f'{day},fixture,A,0,trip,1,2,3,4,100,{n}\n' for day,n in zip(days,[130,140,150,999])))
    assert fit(data,lines,d)==(1,1)
    assert data['groups'][0]['saturday']==2
    assert data['patterns'][0]['offset']==[0,52,92]
    print('Passed missing-input, holdout, demand and segment timing checks')
