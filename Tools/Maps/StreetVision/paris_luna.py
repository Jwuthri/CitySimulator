"""Bounded GPT-6 Luna photo surveys through ChatGPT-authenticated, read-only Codex jobs."""
import argparse
import collections
import concurrent.futures
import datetime
import fcntl
import hashlib
import json
import os
from pathlib import Path
import re
import signal
import subprocess
import time

from draw import ROOT, D, C, digest

B = Path(os.environ.get('PARIS_SURVEY_ROOT', ROOT / 'Build/inputs/StreetVisionParis'))
F = Path(os.environ.get('PARIS_SURVEY_STATUS', ROOT / 'Build/StreetVisionParis'))
L = B/'luna'
MODEL = 'gpt-6-luna'
# Absolute last permitted inference time. Never extends on restart.
END = datetime.datetime.fromisoformat('2027-01-01T17:00:00-08:00').timestamp()
from paris_schema import PROMPT, schema, lines
VERSION = hashlib.sha256((MODEL+PROMPT).encode()).hexdigest()[:16]


def env():
    return {k:v for k,v in os.environ.items() if not k.startswith(('OPENAI_', 'CODEX_API_', 'AZURE_OPENAI'))}


def preflight():
    result = subprocess.run(['codex','login','status'], env=env(), text=True,
                            capture_output=True, check=True)
    if 'Logged in using ChatGPT' not in result.stdout + result.stderr:
        raise RuntimeError('Only ChatGPT login is authorized')


def allowed_event(e):
    item=e.get('item',{})
    if item.get('type','') in ('','agent_message','reasoning','plan'):
        return True
    # The Codex CLI can complete a turn on its secondary transport after a
    # websocket disconnect. This is a diagnostic, not a tool invocation.
    return item['type']=='error' and item.get('message','').startswith('Falling back from WebSockets to HTTPS transport.')


def run_batch(rows, end=END):
    manifest = [dict(key=r['key'],width=round(r['width'],3),sha256=digest(r['path'])) for r in rows]
    stamp = hashlib.sha256((VERSION+json.dumps(manifest)).encode()).hexdigest()[:24]
    folder = L/'jobs'/stamp[:2]/stamp
    folder.mkdir(parents=True,exist_ok=True)
    prompt = PROMPT + '; '.join(f"{i+1}={r['width']:.1f}" for i,r in enumerate(rows))
    cmd = ['codex','exec','--ephemeral','--ignore-user-config','--no-read-memories','--no-subagents',
           '--web-search','disabled','--sandbox','read-only','--model',MODEL,'--effort','low',
           '--skip-git-repo-check','--json','-o',str(folder/'out.txt')]
    for row in rows:
        cmd += ['-i',str(row['path'])]
    schema_path=folder/'schema.json'
    schema_path.write_text(json.dumps(schema(len(rows)),separators=(',',':')))
    cmd += ['--output-schema',str(schema_path),'--',prompt]
    t = time.time()
    if end-t < 30:
        raise TimeoutError('Run deadline')
    with (folder/'inputs.json').open('x') as stream:
        json.dump(dict(model=MODEL,via='codex-chatgpt',start=t,inputs=manifest,protocol=VERSION),stream)
    with (folder/'events.jsonl').open('w') as log, (folder/'stderr.log').open('w') as stderr:
        with subprocess.Popen(cmd, env=env(), cwd=L, stdin=subprocess.DEVNULL, stdout=log, stderr=stderr,
                              start_new_session=True) as p:
            try:
                p.wait(timeout=min(240,end-t-2))
            except subprocess.TimeoutExpired:
                os.killpg(p.pid,signal.SIGTERM)
                try:
                    p.wait(timeout=1)
                except subprocess.TimeoutExpired:
                    os.killpg(p.pid,signal.SIGKILL)
    events = [json.loads(line) for line in (folder/'events.jsonl').read_text().splitlines() if line.strip()]
    complete = next((e for e in events if e['type']=='turn.completed'),None)
    if any(not allowed_event(e) for e in events):
        raise RuntimeError('Unexpected tool in photo survey '+stamp)
    if not complete or p.returncode or not (folder/'out.txt').exists():
        error = str(events[-2:])[-500:]+' '+(folder/'stderr.log').read_text()[-350:]
        raise RuntimeError(stamp+' '+error)
    answer = (folder/'out.txt').read_text()
    result = dict(job=stamp,seconds=round(time.time()-t,2),usage=complete['usage'],lines=list(lines(answer,len(rows))))
    (folder/'complete.json').write_text(json.dumps(result))
    return result


def original():
    sites = json.loads((D/'sites.json').read_text())
    for s in sites:
        path = C/(s['key']+'-wall.jpg')
        s.update(key=f"p5-{s['seed']}-{s['edge']}",path=path,rank=1,street="Rue des Beaux-Arts")
    return sites


def job_folders():
    for root in (L/'jobs').glob('*'):
        yield from root.glob('*/inputs.json')


def jsonlines(path):
    with path.open() as src:
        for line in src:
            if not line.endswith('\n'):
                break
            yield json.loads(line)


def collect(result, rows):
    lines = {}
    for line in result['lines']:
        m = re.match(r'^(\d+)[\s.:)]+(.+)$',line.strip().strip(' `*'))
        if m:
            i = int(m[1])
            lines[i] = m[2] if i not in lines else None
    for i,r in enumerate(rows,1):
        record = dict(key=r['key'],sha256=r['sha256'],job=result['job'],index=i,line=lines.get(i))
        yield record


def monitor(workers, batch, end, *, lettering=False):
    preflight()
    lock = (L/'run.lock').open('a+')
    fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    lock.seek(0); lock.truncate(); print(os.getpid(), file=lock, flush=True)
    reserved = set()
    results = L/'predictions.jsonl'
    recovered = set()
    if results.exists():
        recovered.update(r['key'] for r in jsonlines(results))
    stats = collections.Counter()
    def save(completed, items, stream):
        for record in collect(completed,items):
            k = record['key']
            if k in recovered:
                continue
            recovered.add(k)
            stats['recorded'] += 1
            if not record['line']:
                stats['unparsed'] += 1
            elif record['line']=='X':
                stats['obscured'] += 1
            print(json.dumps(record,separators=(',',':')),file=stream)
        stream.flush()
        stats.update(completed['usage'])
        stats['jobs'] += 1

    with results.open('a') as output:
        for path in job_folders():
            inputs = json.loads(path.read_text())['inputs']
            reserved.update(r['key'] for r in inputs)
            final = path.with_name('complete.json')
            if final.exists():
                save(json.loads(final.read_text()),inputs,output)
        stats['resumed'] = len(recovered)
        current = set()
        inventories = set()
        pending = collections.deque()
        seen = set(reserved)
        pos = 0
        offset = 0
        futures = {}
        failures = 0
        stop = None
        last = 0
        begin = time.time()
        photos = B/('letters.jsonl' if lettering else 'photos.jsonl')
        with concurrent.futures.ThreadPoolExecutor(max_workers=workers) as pool:
            while True:
                for f in list(futures):
                    if not f.done():
                        continue
                    rows = futures.pop(f)
                    try:
                        result = f.result()
                        save(result,rows,output)
                        failures = 0
                    except Exception as e:
                        errors = str(e)
                        print('FAILED',errors[:490],flush=True)
                        stats['failed_jobs'] += 1
                        failures += 1
                        if re.search(r'(limit|quota|authenticat|login|unexpected tool|credits|429|access denied|unauthorized)',errors,re.I) or failures>=3:
                            stop = 'Codex unavailable, see log'
                for name in ('inventory_paris.jsonl','inventory_world.jsonl'):
                    if name not in inventories and (B/name).exists():
                        for row in jsonlines(B/name):
                            current.add(row['key'])
                        inventories.add(name)
                        pos = 0
                        offset = 0
                if photos.exists() and current:
                    with photos.open() as src:
                        src.seek(offset)
                        while True:
                            line = src.readline()
                            if not line.endswith('\n'):
                                break
                            try:
                                rec = json.loads(line)
                            except ValueError:
                                print("Incomplete photo log at",offset,flush=True)
                                break
                            offset=src.tell()
                            if rec['status']!='ok':
                                continue
                            key = rec['key']
                            subject=key
                            if lettering:
                                subject=rec['wall']
                                if key!=subject+'~'+str(rec['index']) or rec['path']!='letters/'+key+'.jpg':
                                    raise ValueError('Inconsistent lettering crop')
                            if subject not in current or key in seen:
                                continue
                            pos+=1
                            seen.add(key)
                            pending.append(dict(key=key,width=rec['width'],sha256=rec['sha256'],path=B/('letters' if lettering else 'walls')/(key+'.jpg')))
                now = time.time()
                if (L/'pause').exists() or now>end-40:
                    stop = 'paused' if (L/'pause').exists() else 'deadline'
                done = (B/'letters-finished' if lettering else L/'photos-finished').exists()
                limit = workers
                if (L/'workers').exists():
                    limit = max(1,min(workers,int((L/'workers').read_text().strip())))
                while not stop and len(futures)<limit and (len(pending)>=batch or (pending and done)):
                    rows = [pending.popleft() for _ in range(min(len(pending),batch))]
                    if any(digest(r['path'])!=r['sha256'] for r in rows):
                        raise ValueError('Crop hash mismatch')
                    futures[pool.submit(run_batch,rows,end)] = rows
                if now-last>20 or stop or (not futures and done):
                    state = dict(time=datetime.datetime.now().isoformat(),elapsed=round(now-begin),queued=len(pending),
                                 active=len(futures),ready=pos,held=len(reserved),inventory=len(current),
                                 total=len(recovered),stop=stop,**stats)
                    print(json.dumps(state),flush=True)
                    tmp = F/'luna.tmp'
                    tmp.write_text(json.dumps(state,indent=2))
                    tmp.replace(F/'luna.json')
                    last = now
                if not futures and (stop or (not pending and done)):
                    break
                time.sleep(1 if not futures else .4)


if __name__=='__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--workers', type=int, required=True)
    parser.add_argument('--batch', type=int, default=16)
    parser.add_argument('--visible', action='store_true',help='Strictly visible rows for clipped views')
    parser.add_argument('--codex-chatgpt', action='store_true', required=True)
    args = parser.parse_args()
    if not 1<=args.workers<=24 or not 1<=args.batch<=20 or time.time()>=END:
        raise SystemExit('Invalid parameters or authorization window expired')
    if args.visible:
        PROMPT = ("Some images stop below the roof. Uniform light grey outside the photograph "
                  "is missing sensor data. Measure only whole visible rows starting with the first "
                  "floor above the street. Never invent higher rows. If no complete window row "
                  "is visible or the bottom of the building is missing, return X. "
                  "Use Z and N as roof and dormer placeholders when the roof is unseen. " + PROMPT)
        VERSION = hashlib.sha256((MODEL+PROMPT).encode()).hexdigest()[:16]
    F.mkdir(parents=True,exist_ok=True)
    L.mkdir(parents=True,exist_ok=True)
    (L/(VERSION+'.txt')).write_text(PROMPT)
    monitor(args.workers,args.batch,END)
