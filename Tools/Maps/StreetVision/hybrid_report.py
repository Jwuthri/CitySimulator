"""Validate replayed runs and generate the local, four-column viewer."""
import csv,json,re
import numpy as np
from hybrid_bench import H,C,digest,save
from hybrid_sources import cameras

def load(file):
    return json.loads(file.read_text())

def report(modes,repeats):
    results={}
    signatures=set()
    checks=[]
    route=None
    for mode in modes:
        passes=[]
        samples=[]
        times=[]
        mem=[]
        for suffix in repeats:
            folder=H/(mode+suffix)
            log=(folder/'player.log').read_text()
            assert '1440x960 GPU=' in log and 'sync=0 cap=-1 paced=False rate=0' in log
            signatures.add((folder/'assembly.sha256').read_text())
            if mode!='current':
                for i,sha in enumerate(load(folder/'surfaces.json')):
                    assert digest(C/'Hybrid'/mode/f'surface-{i}.png')==sha
            if not suffix:
                shots=load(folder/'route.json')['shots']
                if route is None:
                    route=shots
                assert shots==route
                checks.extend(load(folder/'checks.json'))
            else:
                samples.extend(load(folder/'rss.json'))
            records=list(csv.DictReader((folder/'times.csv').open()))
            assert len(records)==1920
            expected=[(f'v{i:02}-street',str(j)) for i in range(1,17) for j in range(1,121)]
            assert [(x['view'],x['frame']) for x in records]==expected
            ms=np.array([float(x['ms']) for x in records])
            times.extend(ms)
            memory=re.findall(r'Street memory (\S+) allocated=(\d+) reserved=(\d+) textures=(\d+) array=(\d+)',log)
            assert len(memory)==16
            assert [m[0] for m in memory]==[e[0] for e in expected[::120]]
            mem.extend([m[1:] for m in memory])
            passes.append(dict(run=folder.name,fps=1000/ms.mean(),p95=np.percentile(ms,95),
                               upload_ms=float(re.search(r'Trial upload ms=([0-9.]+)',log)[1]) if mode!='current' else 0))
        m=np.array(mem,dtype=float)/2**20
        assert np.allclose(m[:,3],{'current':0,'projection':64/3,'hybrid':128/3}[mode])
        results[mode]=dict(frames=len(times),fps=1000/np.mean(times),mean_ms=np.mean(times),p95_ms=np.percentile(times,95),
                           allocated_MiB=np.median(m[:,0]),reserved_MiB=np.median(m[:,1]),array_MiB=np.median(m[:,3]),
                           rss_MiB=np.median(samples)/2**20 if samples else None,
                           peak_rss_MiB=max(samples)/2**20 if samples else None,passes=passes)
    assert len(signatures)==1 and len(checks)==192
    poses=load(H/'poses.json')
    walls=load(H/'sites.json')
    assert len({w['wall']['key'] for w in walls})==16
    for w,r in zip(walls,load(H/'registration.json'),strict=True):
        assert r['key']==w['key'] and w['held'] not in [r['primary']]+[t['id'] for t in r['trials']]
        w['registration']=r
    for p in poses:
        p['source']=cameras[p['panorama']]['source']
        p['sha']=digest(H/p['photo'])
    stats=dict(assembly=signatures.pop(),device=re.search(r'Paris street FPS (.+)',log)[1],
               camera_checks=len(checks),max_deg=max(x['deg'] for x in checks),max_axis_m=max(x['metres'] for x in checks),
               blended=sum(w['registration']['secondary_weight']>.001 for w in walls),results=results)
    save(H/'results.json',stats)
    save(H/'references.json',poses)
    print(json.dumps(stats,indent=2))
    return dict(stats=stats,walls=walls,poses=poses)

if __name__=='__main__':
    from pathlib import Path
    import sys
    model=report(['current','projection','hybrid'],['']+sys.argv[1:])
    template=Path(__file__).with_name('hybrid_viewer.html').read_text()
    (H/'compare.html').write_text(template.replace('__DATA__',json.dumps(model,ensure_ascii=False).replace('</','<\\/')))
