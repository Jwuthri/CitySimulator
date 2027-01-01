"""Prioritise untested alternative angles on still unresolved Paris walls."""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path

from paris_luna import B, jsonlines
from paris_photo_match import compact

E=B/'evening'


def covered(roots):
    seen=defaultdict(set)
    usable=set()
    lower=set()
    for d in roots:
        pred={r['key']:r['line'] for r in jsonlines(d/'luna/predictions.jsonl')}
        reviews={r['key']:json.loads(r['line']) for r in jsonlines(d/'review/predictions.jsonl') if r['line']}
        for r in jsonlines(d/'photos.jsonl'):
            k=r['key']
            seen[k].add(r['sid'])
            if r.get('status')!='ok':continue
            if pred.get(k)=='X':continue
            if k in reviews and (reviews[k]['plane']!='single' or reviews[k]['rows']==0):continue
            # Leave a pending successful crop to its independent review.
            if r.get('extent')=='lower':
                lower.add(k)
            else:
                usable.add(k)
    return seen,usable,lower


def schedule(out,roots,offline=False):
    seen,usable,lower=covered(roots)
    plans=[
        (B/'extra_tall/schedule.jsonl',0),
        (B/'extra_sources/ground_pinhole.jsonl',1),
        (B/'extra_sphere/schedule-2.jsonl',0),
        (B/'extra_sphere/schedule-3.jsonl',1),
        *[(E/f'pin{n}.jsonl',n*.65) for n in range(4)],
        (B/'extra_sources/wider_sphere.jsonl',3),
        (B/'extra_sources/long_pinhole.jsonl',5)
    ]
    # Exclude even the as-yet unprocessed assignments from the primary scan.
    reserved={}
    for path in (B/'extra_sphere/schedule.jsonl',E/'pin0.jsonl'):
        for group in jsonlines(path):
            for site in group['sites']:
                reserved.setdefault(site['key'],group['source']['id'])
    choices={}
    for path,penalty in plans:
        if not path.exists():continue
        for group in jsonlines(path):
            src=group['source']
            cached=(B/src['path']).exists()
            if offline and not cached:continue
            for site in group['sites']:
                k=site['key']
                if k in usable or src['id']==reserved.get(k) or src['id'] in seen.get(k,()):continue
                if k in reserved and k not in seen:continue
                low=site.get('lower_only',False) or not site.get('proposed_full',True)
                if k in lower and low:continue
                rank=penalty+float(site['score'])*.42
                if low and not site.get('lower_only',False):rank+=4.
                if k in lower:rank+=.85
                if site.get('novel',site.get('first')):rank-=.5
                if site.get('new_street'):rank-=1.
                if cached:rank-=.45
                if k in choices and choices[k][0]<=rank:continue
                choices[k]=(rank,src,dict(site,priority=round(rank,4)),cached)
    counts=Counter()
    result={}
    for rank,src,site,cached in sorted(choices.values(),key=lambda v:v[0]):
        counts[site['plan']]+=1
        counts['cached' if cached else 'network']+=1
        g=result.setdefault(src['id'],dict(source=src,sites=[]))
        g['sites'].append(site)
    with out.open('x') as fp:
        for g in result.values():print(compact(g),file=fp)
    print(out,len(choices),'walls',len(result),'cameras',counts)


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('out',type=Path)
    p.add_argument('roots',nargs='+',type=Path)
    p.add_argument('--cached-only',action='store_true')
    a=p.parse_args()
    schedule(a.out,a.roots,a.cached_only)
