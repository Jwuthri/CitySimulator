"""Audit the independent Codex pools and aggregate unique photographic coverage."""
from collections import Counter
import datetime
import json
from pathlib import Path

from paris_luna import B, END, MODEL, jsonlines


def read(path):
    return json.loads(path.read_text())


def usage(roots):
    tokens=Counter()
    events=[]
    batches={}
    skipped=[]
    for root in roots:
        for sub in ('luna','signs','lettering','review'):
            pool=root/sub
            if not (pool/'predictions.jsonl').exists():continue
            label=root.name+'/'+sub
            queries=set()
            done=set()
            costs=Counter()
            missing=[]
            n=0
            for record in pool.glob('jobs/*/*/inputs.json'):
                request=read(record)
                t=request['start']
                if request['via']!='codex-chatgpt' or request['model']!=MODEL or t>=END:
                    raise ValueError(record)
                keys=[r['key'] for r in request['inputs']]
                if set(keys)&queries or len(set(keys))!=len(keys):raise ValueError('Duplicate request '+label)
                queries.update(keys)
                final=record.with_name('complete.json')
                if not final.exists():
                    missing.append(str(record.parent))
                    continue
                result=read(final)
                if result['job']!=record.parent.name or t+result['seconds']>END:
                    raise ValueError('Invalid completion '+str(final))
                events.extend([(t,1),(t+result['seconds'],-1)])
                n+=1
                done.update(keys)
                costs.update(result['usage'])
            preds=list(jsonlines(pool/'predictions.jsonl'))
            if len(preds)!=len(done) or done!={p['key'] for p in preds}:
                raise ValueError('Job journal differs from predictions '+label)
            assets=root/('letters.jsonl' if sub=='lettering' else 'photos.jsonl')
            usable={p['key'] for p in jsonlines(assets) if p['status']=='ok'}
            batches[label]=dict(completed=n,images=len(done),ready=len(usable),queue_left=len(usable-queries),
                                incomplete=missing,empty=sum(not p['line'] for p in preds),
                                obscured=sum(p['line']=='X' for p in preds),usage=costs)
            tokens.update(costs)
            skipped.extend(missing)
    active=peak=0
    for _,step in sorted(events):
        active+=step
        peak=max(peak,active)
    def stamp(t):
        return datetime.datetime.fromtimestamp(t).astimezone().isoformat(timespec='seconds')
    return dict(model=MODEL,via='codex-chatgpt',jobs=len(events)//2,incomplete=len(skipped),peak=peak,
                tokens=tokens,first=stamp(min(events)[0]),last=stamp(max(events)[0]),pools=batches)


def assess(folder,roots):
    base=roots[0]
    old={r['key']:r['basis'] for r in jsonlines(B/'baseline/ParisStreetVision.jsonl')}
    latest={}
    secondary=Counter()
    for row in jsonlines(folder/'ParisStreetVision.jsonl'):
        k=row['key']
        latest[k]=row['basis']
        if row.get('surveyJob'):secondary[row['basis']]+=1
    if old.keys()-latest.keys():raise ValueError('Lost earlier facade')
    for k,v in old.items():
        if v=='photo' and latest[k]!='photo':raise ValueError('Lost earlier survey '+k)
    baseline=set()
    assigned=set()
    accepted=set()
    cameras=set()
    verified=set()
    measures=Counter()
    proof={}
    for root in roots:
        if (root/'camera-checks.jsonl').exists():
            for rec in jsonlines(root/'camera-checks.jsonl'):
                verified.add((rec['key'],rec['sha256']))
        for photo in jsonlines(root/'photos.jsonl'):
            k=photo['key']
            assigned.add(k)
            if photo.get('status')!='ok':continue
            accepted.add(k)
            if root==base:baseline.add(k)
            cameras.add(photo['source']['id'])
            if root!=base:
                pair=(k,photo['sha256'])
                if pair in proof:raise ValueError('Repeated input '+k)
                proof[pair]=root.name
                measures['new_observations']+=1
            if photo.get('extent')=='lower':measures['lower_crops']+=1
        if (root/'letters.jsonl').exists():
            for r in jsonlines(root/'letters.jsonl'):
                measures['hd_ready' if r['status']=='ok' else 'hd_other']+=1
        if (root/'review/predictions.jsonl').exists():
            for r in jsonlines(root/'review/predictions.jsonl'):
                verdict=json.loads(r['line']) if r.get('line') else {}
                measures['review_'+verdict.get('plane','missing')]+=1
    origins=set()
    for manifest in ('photos.jsonl','retail.jsonl'):
        for p in jsonlines(B/manifest):
            pair=(p['key'],p['sha256'])
            if pair not in proof:continue
            if not p.get('reviewJob') or p['review']['plane']!='single':
                raise ValueError('Unverified selection '+p['key'])
            if proof[pair].startswith(('pass','visible')) and pair not in verified:
                raise ValueError('Missing sensor replay '+p['key'])
            origins.add(pair)
    measures.update(candidate_walls=len(assigned),screened_walls=len(accepted),initial_screened=len(baseline),
                    initial_candidates=read(base/'schedule.summary.json')['planned'],new_screened_walls=len(accepted-baseline),
                    cameras=len(cameras),replayed=len(verified),chosen_new_crops=len(origins),
                    hd_bytes=sum(p.stat().st_size for p in (base/'hd').glob('*.jpg')))
    return dict(previous=Counter(old.values()),current=Counter(latest.values()),retail_pass=secondary,collection=measures)


def data(folder):
    roots=[Path(p) for p in read(B/'combined.json')['sources']]
    result=assess(folder,roots)
    audit=roots[0]/'evening/letters-combined-audit.json'
    if audit.exists():
        hd=read(audit)
        if hd['verified'] and hd['raw_crops']==result['collection']['hd_ready']:
            result['shop_images']=hd
    (folder/'expansion.json').write_text(json.dumps(result,indent=2))
    return result,usage(roots)
