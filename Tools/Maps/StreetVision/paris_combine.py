"""Select the strongest usable evidence per Paris wall without changing a source run.

Material and shop surveys stay together with their exact input and optional HD
crops. A different camera can supply a better geometry reading of that wall.
Never transfer shop readings between exposures or publish an unverified output.
"""
import argparse
import collections
import contextlib
import json
import re
from pathlib import Path
from functools import lru_cache

from paris_compile import PACKAGE, compile_candidate, inventory
from paris_luna import B, F, END, MODEL, jsonlines
from paris_photo_match import compact
from paris_retail import clean


def keyed(path,successful=False):
    items={}
    if path.exists():
        for v in jsonlines(path):
            if successful and v['status']!='ok':continue
            k=v['key']
            if k in items:raise ValueError('Duplicate input '+k+' in '+str(path))
            items[k]=v
    return items


class Survey:
    def __init__(self,root):
        self.root=root
        self.name=root.name if root!=B else 'original'
        self.geo=keyed(root/'luna/predictions.jsonl')
        self.shops=keyed(root/'signs/predictions.jsonl')
        self.ph=keyed(root/'photos.jsonl',True)
        self.reviews=keyed(root/'review/predictions.jsonl')
        self.judgments={}
        if root!=B:
            for k,p in self.reviews.items():
                if not p['line']:continue
                folder=root/'review/jobs'/p['job'][:2]/p['job']
                req,result=check_review(folder)
                i=p['index']
                raw=req['inputs'][i-1]
                if (p['sha256']!=self.ph[k]['sha256'] or raw['key']!=k or raw['sha256']!=p['sha256']
                        or result['lines'][i-1]!=str(i)+' '+p['line']):
                    raise ValueError('Invalid review '+k)
                self.judgments[k]=json.loads(p['line'])
        self.hd=keyed(root/'lettering/predictions.jsonl')
        letters=keyed(root/'letters.jsonl',True)
        self.closeups=collections.defaultdict(list)
        for k,r in self.hd.items():
            frame=letters[k]
            wall=frame['wall']
            if (frame['sign_job']!=self.shops[wall]['job'] or frame['wall_sha256']!=self.ph[wall]['sha256']
                    or r['sha256']!=frame['sha256'] or frame['path']!='letters/'+k+'.jpg'
                    or frame['source']['id']!=self.ph[wall]['source']['id']):
                raise ValueError('Wrong shop or camera for '+k)
            self.closeups[wall].append((frame,r))
        for k,p in list(self.geo.items())+list(self.shops.items()):
            if self.ph.get(k,p)['sha256']!=p['sha256']:raise ValueError('Bad origin '+k)
        print(self.name,'geometry',len(self.geo),'shops',len(self.shops),'detail',len(self.hd))

    def lower(self,k):
        return self.ph.get(k,{}).get('extent')=='lower'

    def suitable(self,k,shop=False):
        if self.root==B:
            return True
        verdict=self.judgments.get(k)
        if not verdict or verdict['plane']!='single':
            return False
        if shop:
            if verdict['street']=='visible':return True
            item=json.loads(self.shops[k]['line'])
            return not item['shops'] and item['skin'] not in ('unknown','blank') and not self.lower(k)
        return verdict['rows']>0 and (not self.lower(k) or verdict['street']=='visible')

    def frame(self,k):
        if self.root==B:return self.ph[k]
        return dict(self.ph[k],review=self.judgments[k],reviewJob=self.reviews[k]['job'])

    def retail_rank(self,k,geometry):
        details=json.loads(self.shops[k]['line'])
        names=sum(bool(clean(s['sign'])) for s in details['shops'])
        names+=sum(bool(r['line'] and clean(json.loads(r['line']))) for frame,r in self.closeups[k])
        return (names, bool(details['shops']), not self.lower(k),
                details['skin'] not in ('unknown','blank'),self is geometry)

    def geometry(self,s):
        k=s['key']
        row=self.geo[k]
        return compile_candidate((dict(s,path=self.root/'walls'/(k+'.jpg'),lower_only=self.lower(k)),row))[3] is not None


@lru_cache(maxsize=256)
def check_review(folder):
    req=json.loads((folder/'inputs.json').read_text())
    result=json.loads((folder/'complete.json').read_text())
    if (req['via']!='codex-chatgpt' or req['model']!=MODEL or req['start']>=END
            or result['job']!=folder.name):
        raise ValueError(folder)
    return req,result


def combine(dest,roots):
    if dest.exists():raise FileExistsError(dest)
    surveys=[Survey(r) for r in [B,*roots]]
    original=surveys[0]
    # Always retain the first release's accepted geometry. Include the pilot,
    # whose imagery predates the city survey and lives in its own directory.
    frozen={r['key'] for r in jsonlines(F/'release/direct'/PACKAGE)}
    if frozen-original.geo.keys():raise ValueError('Missing original measurement')
    fixed=set(original.geo)-original.ph.keys()
    if len(fixed)!=16:raise ValueError('Pilot identity')
    dest.mkdir(parents=True)
    (dest/'baseline').symlink_to(F/'release',target_is_directory=True)
    for d in ('walls','retail','letters'):
        (dest/d).mkdir()
    for f in ('inventory_paris.jsonl','inventory_world.jsonl','attributes.jsonl','context.jsonl',
              'sd','rect','hd','photo-producers.json','ParisStreetBoundary.json'):
        if (B/f).exists():(dest/f).symlink_to(B/f)
    for kind in ('luna','signs','lettering'):
        (dest/kind/'jobs').mkdir(parents=True)
    linked={}
    totals=collections.Counter()
    with contextlib.ExitStack() as stack:
        def new(path):
            return stack.enter_context((dest/path).open('x'))
        jobs={sub:new(sub+'/predictions.jsonl') for sub in ('luna','signs','lettering')}
        photo=new('photos.jsonl')
        retail=new('retail.jsonl')
        hd=new('letters.jsonl')
        picks=new('selection.jsonl')

        def add(survey,kind,p):
            job=p['job']
            if not re.fullmatch(r'[a-f0-9]{24}',job):raise ValueError(job)
            d=Path(kind)/'jobs'/job[:2]/job
            if d not in linked:
                (dest/d).parent.mkdir(exist_ok=True)
                (dest/d).symlink_to(survey.root/d)
                linked[d]=survey.root
            elif linked[d]!=survey.root:raise ValueError('Ambiguous job '+job)
            print(compact(p),file=jobs[kind])

        for s in inventory():
            k=s['key']
            if k in fixed:
                add(original,'luna',original.geo[k])
                totals['pilot']+=1
                continue
            options=[q for q in surveys if k in q.geo and q.geo[k].get('line') not in ('X','',None) and q.suitable(k)]
            options.sort(key=lambda q:(q.lower(k),-q.ph[k].get('observed',0) if q.lower(k) else 0))
            selected=None
            if k in frozen:selected=original
            elif len(options)>1:selected=next((q for q in options if q.geometry(s)),None)
            elif options:selected=options[0]
            observed=[q for q in surveys if k in q.shops and q.shops[k].get('line') and q.suitable(k,True)]
            stores=max(observed,key=lambda q:q.retail_rank(k,selected),default=None)
            if selected is None and stores is None:continue
            if selected:
                add(selected,'luna',selected.geo[k])
                print(compact(selected.frame(k)),file=photo)
                (dest/'walls'/(k+'.jpg')).symlink_to(selected.root/'walls'/(k+'.jpg'))
                totals['geometry_'+selected.name]+=1
                totals['lower_candidates']+=int(selected.lower(k))
            if stores:
                add(stores,'signs',stores.shops[k])
                print(compact(stores.frame(k)),file=retail)
                (dest/'retail'/(k+'.jpg')).symlink_to(stores.root/'walls'/(k+'.jpg'))
                totals['retail_'+stores.name]+=1
                totals['alternate_retail_source']+=int(selected is not None and stores is not selected)
                for frame,pred in stores.closeups.get(k,()):
                    add(stores,'lettering',pred)
                    print(compact(frame),file=hd)
                    (dest/frame['path']).symlink_to(stores.root/frame['path'])
                    totals['detail']+=1
            print(compact(dict(key=k,geometry=selected and selected.name,retail=stores and stores.name,
                               lower=bool(selected and selected.lower(k)))),file=picks)
    print(dict(totals))
    (dest/'combined.json').write_text(json.dumps(dict(sources=[str(q.root) for q in surveys],counts=totals),indent=2))


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('dest',type=Path)
    p.add_argument('roots',nargs='+',type=Path)
    args=p.parse_args()
    combine(args.dest.absolute(),[r.absolute() for r in args.roots])
