"""Drain a running survey after the last photograph, then stage it for validation.

Never launches Codex, makes a network request or installs a build. The photo worker
holds an exclusive lock until all streams have been flushed. The Codex worker then
gets one marker and consumes the final partial batch before releasing its own lock.
"""
import argparse
from collections import Counter
import datetime
import fcntl
import json
from pathlib import Path
import subprocess
import time

from paris_luna import B, F, L, END, jsonlines, job_folders


def locked(path):
    with path.open('r') as f:
        try:
            fcntl.flock(f,fcntl.LOCK_EX|fcntl.LOCK_NB)
            return False
        except BlockingIOError:
            return True


def collect(dest,pool=L):
    attempted=set()
    completed=set()
    models=Counter()
    protocols=Counter()
    costs=Counter()
    n=0
    failures=[]
    for path in pool.glob('jobs/*/*/inputs.json'):
        req=json.loads(path.read_text())
        if req['via']!='codex-chatgpt' or req['model']!='gpt-6-luna' or req['start']>=END:
            raise ValueError(path)
        models[req['model']]+=1
        protocols[req['protocol']]+=1
        for item in req['inputs']:
            k=item['key']
            if k in attempted:
                raise ValueError('Multiple attempts for '+k)
            attempted.add(k)
        result=path.with_name('complete.json')
        if result.exists():
            n+=1
            costs.update(json.loads(result.read_text())['usage'])
            completed.update(r['key'] for r in req['inputs'])
        else:
            failures.append(path.parent.name)
    predictions=list(jsonlines(pool/'predictions.jsonl'))
    recorded={p['key'] for p in predictions}
    if completed!=recorded or len(recorded)!=len(predictions):
        raise ValueError('Mismatch between recorded predictions and jobs')
    images=B/('letters.jsonl' if pool.name=='lettering' else 'photos.jsonl')
    ready={p['key'] for p in jsonlines(images) if p.get('status')=='ok'}
    report=dict(models=models,protocols=protocols,usage=costs,complete_jobs=n,
                incomplete_jobs=failures,reserved=len(attempted),predictions=len(predictions),
                no_line=sum(not p['line'] for p in predictions),obscured=sum(p['line']=='X' for p in predictions),
                ready=len(ready),unattempted=len(ready-attempted),pilot=len(attempted-ready))
    print(report,flush=True)
    dest.write_text(json.dumps(report,indent=2))
    return report


def finish(name):
    pools=[L,B/'signs']
    while locked(B/'photos.lock'):
        if time.time()>=END or not all(locked(p/'run.lock') for p in pools):
            raise RuntimeError('Photo queue still active after Codex stopped')
        if min((p/'luna.json').stat().st_mtime for p in [F,F/'signs'])<time.time()-200:
            raise RuntimeError('Stale Codex progress')
        if (B/'photography.log').stat().st_mtime<time.time()-420:
            raise RuntimeError('Stale photo progress')
        time.sleep(30)
    end=(B/'photography.log').read_text().strip().splitlines()[-1]
    print(end,flush=True)
    if not (end.startswith('finished') and end.endswith('remaining groups 0')):
        raise RuntimeError('Incomplete photography')
    planned={r['key'] for group in jsonlines(B/'schedule.jsonl') for r in group['sites']}
    photos=list(jsonlines(B/'photos.jsonl'))
    if len(photos)!=len(planned) or {r['key'] for r in photos}!=planned:
        raise RuntimeError('Unaccounted camera assignments')
    for p in pools:
        (p/'photos-finished').touch()
    while any(locked(p/'run.lock') for p in pools):
        if time.time()>END+10:
            raise RuntimeError('Unexpected Codex lock')
        time.sleep(5)
    for pool,dest in zip(pools,[F,F/'signs']):
        report=collect(dest/'usage.json',pool)
        if report['unattempted'] or report['incomplete_jobs']:
            raise RuntimeError('Incomplete survey of '+str(pool))
    while locked(B/'lettering/run.lock'):
        if time.time()>END+10:
            raise RuntimeError('Unexpected lettering lock')
        time.sleep(10)
    if not (B/'letters-finished').exists():
        raise RuntimeError('HD shop imagery incomplete')
    signs=collect(F/'lettering/usage.json',B/'lettering')
    if signs['unattempted'] or signs['incomplete_jobs']:
        raise RuntimeError('Incomplete lettering pass')
    print(datetime.datetime.now(),'Staging outputs',flush=True)
    subprocess.run([str(Path(__file__).with_name('paris_stage.sh')),name,'stage'],check=True)


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('name')
    p.add_argument('--audit-only',action='store_true')
    args=p.parse_args()
    if args.audit_only:
        collect(F/(args.name+'-audit.json'))
    else:
        finish(args.name)
