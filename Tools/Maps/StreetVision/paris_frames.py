"""Compare uncapped, fixed camera intervals. No performance extrapolation to live play."""
import argparse
from collections import defaultdict
import csv
import json
from pathlib import Path
import re

import numpy as np


def read(folder):
    data=defaultdict(list)
    log=(folder/'player.log').read_text()
    settings=re.search(r'^Paris street FPS (.*sync=0 cap=-1 paced=False rate=0.*)$',log,re.M)
    if not settings or 'frame mismatch' in log:
        raise RuntimeError('Unverified capture')
    checks={r['key']:r for r in json.loads((folder/'checks.json').read_text()) if r['key'].endswith('-street')}
    with (folder/'times.csv').open() as src:
        for r in csv.DictReader(src):
            name=r['view']
            ms=float(r['ms'])
            if int(r['frame'])!=len(data[name])+1 or not 0<ms<1e4:
                raise ValueError((name,r))
            data[name].append(ms)
    if data.keys()!=checks.keys() or not data or any(len(t)!=120 for t in data.values()):
        raise RuntimeError('Missing views or intervals')
    for k,v in checks.items():
        if not v['ready'] or v['deg']>.04 or v['metres']>.02:
            raise RuntimeError('Camera mismatch '+k)
    return data,(settings.group(1),(folder/'assembly.sha256').read_text(),[c['photo'] for c in checks.values()])


def summarize(t):
    return dict(frames=len(t),fps=round(1000/np.mean(t),2),median_ms=round(np.median(t),3),
                p95_ms=round(np.percentile(t,95),3),p99_ms=round(np.percentile(t,99),3))


def compare(folder):
    a,ref=read(folder/'before')
    b,test=read(folder/'after')
    if ref!=test or a.keys()!=b.keys():
        raise RuntimeError('Views, reference photos, settings or assembly changed')
    def pair(x,y):
        return dict(before=summarize(x),after=summarize(y),fps_pct=round((np.mean(x)/np.mean(y)-1)*100,2))
    total=pair(sum(a.values(),[]),sum(b.values(),[]))
    report=dict(settings=ref[0],sha256=ref[1],views=len(a),total=total,
                by_pose={k:pair(a[k],b[k]) for k in a})
    (folder/'frames.json').write_text(json.dumps(report,indent=2))
    print(ref[0],len(a),'poses',total)


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('folder',type=Path)
    compare(p.parse_args().folder)
