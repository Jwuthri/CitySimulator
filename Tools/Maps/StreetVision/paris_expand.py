"""Additional independent photographic views. One success per wall per pass.

Scan untried cameras, starting with fully visible elevations. Stream accepted
photographs into a separate Codex queue. The raw assignment logs remain intact.
"""
import argparse
import collections
import concurrent.futures as cf
import datetime
import fcntl
import shutil
import time
from pathlib import Path

import cv2

import paris_photos as photo
from paris_luna import B, F, jsonlines, END
from paris_photo_match import compact

E = B/'evening'


class Storage(photo.Limit):
    marker=B/'pano-retry-until'

    def wait(self):
        if self.offline:raise RuntimeError('Uncached camera requested during offline run')
        while True:
            try:
                remaining=float(self.marker.read_text())-time.time()
            except FileNotFoundError:
                remaining=0
            if remaining<=0:
                return super().wait()
            if self.halted or photo.STOP.exists() or time.time()>=self.end:
                raise InterruptedError('Acquisition stopped')
            time.sleep(min(1,remaining))

    def slowdown(self,response):
        super().slowdown(response)
        until=time.time()+self.next-time.monotonic()
        if self.marker.exists():
            until=max(until,float(self.marker.read_text()))
        tmp=self.marker.with_suffix('.sd')
        tmp.write_text(str(until))
        tmp.replace(self.marker)


def setup(name):
    run=E/name
    (run/'walls').mkdir(exist_ok=True,parents=True)
    for sub in ['luna','signs']:
        (run/sub).mkdir(exist_ok=True)
    for item in ['inventory_paris.jsonl','inventory_world.jsonl','attributes.jsonl','context.jsonl','sd','rect']:
        if not (run/item).exists():
            (run/item).symlink_to(B/item)
    return run


def generate(run,plans,skip):
    used=set()
    for r in jsonlines(B/'photos.jsonl'):
        k=r['key']
        used.add((k,r['sid']))
        if 'primary_sid' in r:used.add((k,r['primary_sid']))
        for sid,_ in r.get('alternate_attempts',[]):used.add((k,sid))
    done=set()
    for path in E.glob('pass*/photos.jsonl'):
        for rec in jsonlines(path):
            used.add((rec['key'],rec['sid']))
            if path.parent==run and rec['status']=='ok':
                done.add(rec['key'])
    for path in skip:
        for row in jsonlines(path):
            if row.get('basis','photo')=='photo':
                done.add(row['key'])
    cameras={}
    owned=set()
    for name in plans:
        for group in jsonlines(name):
            src=group['source']
            sid=src['id']
            for site in group['sites']:
                k=site['key']
                if k in done or k in owned or (k,sid) in used:continue
                if site['width']>50 or (site['h']>35 and not site.get('lower_only')):continue
                owned.add(k)
                g=cameras.setdefault(sid,dict(source=src,sites=[]))
                g['sites'].append(site)
    def priority(group):
        src=group['source']
        cached=(B/src['path']).exists()
        full=any(s.get('proposed_full',True) for s in group['sites'])
        unseen=any(s.get('novel',s['first']) for s in group['sites'])
        priority=min(s.get('priority',0) for s in group['sites'])
        return (not cached,priority,not full,not unseen,-len(group['sites']),min(s['score'] for s in group['sites']))
    result=sorted(cameras.values(),key=priority)
    print('plan',run,len(owned),'walls',len(result),'cameras',sum((B/g['source']['path']).exists() for g in result),'cached')
    return result


def run(args):
    archive=setup(args.name)
    lease=((archive if args.cached_only else B)/'photos.lock').open('a')
    fcntl.flock(lease,fcntl.LOCK_EX|fcntl.LOCK_NB)
    photo.WALLS=archive/'walls'
    cv2.setNumThreads(1)
    until=datetime.datetime.fromisoformat(args.until)
    if until.tzinfo is None or until.timestamp()>END:raise ValueError('Window')
    limit=Storage(args.rpm,until.timestamp())
    limit.offline=args.cached_only
    groups=generate(archive,args.plan,args.skip)
    recent=collections.deque(maxlen=25)
    counts=collections.Counter()
    start=time.time()
    i=0
    def handle(group):
        cached=(B/group['source']['path']).exists()
        records=photo.compute(group,limit)
        for rec,site in zip(records,group['sites']):
            if site.get('lower_only'):
                if not 7.5<=site['estimate']<=25:raise ValueError('Invalid lower extent')
                rec.update(extent='lower',observed=site['estimate'],lower_only=True)
            for key in ('estimate','survey_height','clear_rays','proposed_full','novel'):
                if key in site:rec[key]=site[key]
        return records,cached
    def progress(label):
        print(datetime.datetime.now().isoformat(timespec='seconds'),label,'elapsed',int(time.time()-start),
              'remaining',len(groups)-i,dict(counts),flush=True)
    with cf.ThreadPoolExecutor(max_workers=args.workers) as pool,(archive/'photos.jsonl').open('a') as out:
        pending=set()
        while pending or i<len(groups):
            if shutil.disk_usage(B).free<35*1024**3 or (archive/'stop').exists():
                limit.halted=True
            while (i<len(groups) and len(pending)<args.workers and not limit.halted
                   and not photo.STOP.exists() and time.time()<limit.end):
                pending.add(pool.submit(handle,groups[i]))
                i+=1
            if not pending:break
            ready,pending=cf.wait(pending,return_when=cf.FIRST_COMPLETED)
            for task in ready:
                records,cached=task.result()
                if not records:continue
                for rec in records:
                    print(compact(rec),file=out)
                    counts[rec.get('reason','ok')]+=1
                    if rec['status']=='ok':counts[rec['projection']]+=1
                out.flush()
                recent.append(records[0].get('reason')=='storage')
                counts['cameras']+=1
                counts['cached' if cached else 'fetched']+=1
                if sum(recent)>=15:limit.halted=True
                if counts['cameras']%100==0 or counts['cameras'] in (1,10):progress('scan')
    progress('finished')


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('name')
    p.add_argument('plan',nargs='+',type=Path)
    p.add_argument('--skip',type=Path,action='append',default=[])
    p.add_argument('--cached-only',action='store_true')
    p.add_argument('--until',default='2027-01-01T16:42:00-08:00')
    p.add_argument('--rpm',type=int,choices=range(1,541),default=420)
    p.add_argument('--workers',type=int,choices=range(1,17),default=16)
    run(p.parse_args())
