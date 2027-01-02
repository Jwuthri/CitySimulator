"""Capture automatic Panoramax poses in the single official Mac build."""
import argparse
from contextlib import closing
import os
import json
from pathlib import Path
import re
import select
import subprocess
import time

import cv2
import numpy as np

from draw import ROOT, digest, save
from paris_luna import B, F, jsonlines
from paris_compile import inventory, PACKAGE
from project import pinhole, project, basis

APP=ROOT/'Build/Fusion-Master/Tidehaven.app'
ASSEMBLY=APP/'Contents/Resources/Data/Managed/Assembly-CSharp.dll'


def same_route(path, folder):
    # Fixed cohorts include every angle, even if the observed shape fell back.
    import shutil
    rows={r['key'] for r in jsonlines(path/PACKAGE)}
    poses=json.loads((folder/'poses.json').read_text())
    reference={r['key']:r['photo'] for r in json.loads((folder/'after/checks.json').read_text())}
    for r in poses:
        if r['site'] not in rows:
            raise ValueError('Missing frozen comparison '+r['site'])
        photo='photo-'+r['key']+'.jpg'
        if digest(folder/photo)!=reference[r['key']]:
            raise ValueError('Changed source photograph '+r['key'])
        shutil.copyfile(folder/photo,path/photo)
    shutil.copyfile(folder/'poses.json',path/'poses.json')


def routes(path, districts, both):
    measured={r['key']:r['eave'] for r in jsonlines(path/PACKAGE) if r.get('basis','photo')=='photo'}
    images={r['key']:r for r in jsonlines(B/'photos.jsonl') if r['status']=='ok' and
            r['key'] in measured and r['source'].get('projection')!='pinhole' and 'matrix' in r}
    chosen={}
    for s in inventory():
        k=s['key']
        if k not in images or s['arr'] not in districts:
            continue
        p=images[k]
        score=(p['score']+p['fit']['median']*.45+
               abs(np.log(s['width']/15))*.83+abs(measured[k]-16)*.035+
               .5*(s['rank']>1)+.6*(not s['addresses'])+.35*(p['source']['author']!='immergis'))
        if score<chosen.get(s['arr'],[1e9])[0]:
            chosen[s['arr']]=(score,s,p)
    poses=[]
    for arr,(_,s,info) in sorted(chosen.items()):
        k=s['key']
        src=info['source']
        photo=B/src['path']
        if digest(photo)!=src['sha256']:
            raise ValueError(k)
        im=cv2.imread(str(photo),cv2.IMREAD_COLOR|cv2.IMREAD_IGNORE_ORIENTATION)
        mid=(np.array(s['left'])+s['right'])/2
        along=(np.array(s['right'])-s['left'])/s['width']
        eye=np.r_[src['gps'],src['height']]
        dist=np.linalg.norm(mid-eye[:2])
        lo=np.degrees(np.arctan2(-eye[2],dist))
        hi=np.degrees(np.arctan2(min(24,measured[k]+2)-eye[2],dist))
        for style in (['front','street'] if both else ['front']):
            if style=='front':
                aim=np.r_[mid,eye[2]+dist*np.tan(np.radians((lo+hi)/2))]
                fov=float(np.clip(hi-lo+10,65,115))
            else:
                direction=1 if np.dot(eye[:2]-mid,along)>0 else -1
                aim=np.r_[mid+direction*along*dist*1.16,eye[2]+dist*.55]
                fov=76.
            label=f'arr{arr:02}-{style}'
            view=project(im,np.array(info['matrix']),pinhole(1440,960,fov)@basis(aim-eye))
            if not cv2.imwrite(str(path/('photo-'+label+'.jpg')),view,[cv2.IMWRITE_JPEG_QUALITY,95]):
                raise IOError(label)
            poses.append(dict(key=label,site=k,arr=arr,street=s['street'],point=s['location'],eye=eye,aim=aim,
                              fov=fov,source=src,source_map=s['source_map'],width=s['width']))
    if {r['arr'] for r in poses}!=set(districts):
        raise ValueError('No valid reference for some requested districts')
    save(path/'poses.json',poses)


def capture(folder,baseline=False,installed=False,reference=None):
    out=folder/('before' if baseline else 'after')
    out.mkdir(exist_ok=True)
    if (out/'player.log').exists():
        raise FileExistsError(out)
    def xyz(v):
        return dict(x=v[0],y=v[2],z=v[1])
    shots=[dict(key=r['key'],site=r['site'],eye=xyz(r['eye']),aim=xyz(r['aim']),fov=r['fov'])
           for r in json.loads((folder/'poses.json').read_text())]
    save(out/'route.json',dict(shots=shots))
    options=['-noParisStreetVision'] if baseline else ['-parisStreetCheck']
    if reference is not None:
        if not baseline:raise ValueError('Use the old release only for the earlier view')
        options=['-parisStreetCheck','-parisStreetVision',str(reference/'package/ParisStreetVision.bin')]
    if not baseline and not installed:
        packed=folder/'package/ParisStreetVision.bin'
        options+=['-parisStreetVision',str(packed if packed.exists() else folder/PACKAGE)]
    args=['./Tools/mac.sh','play','--no-build','--foreground','-atlasQA','-streetVisionQA',
          '-parisStreetCapture','-screen-fullscreen','0','-screen-width','1440','-screen-height','960',
          '-runInBackground','-logFile',str(out/'player.log'),*options]
    subprocess.run(['codesign','--verify',APP],check=True)
    signature=digest(ASSEMBLY)
    with (out/'launch.log').open('w') as stream:
        subprocess.run(args,check=True,stdout=stream,stderr=subprocess.STDOUT)
    if signature!=digest(ASSEMBLY):
        raise RuntimeError('Player changed during capture')
    (out/'assembly.sha256').write_text(signature)
    verify(folder,baseline,reference)


def check_package(folder,dest):
    for file in ("ParisStreetVision.bin","ParisStreetVision.idx","ParisStreetSources.tsv","ParisStreetBoundary.json"):
        if digest(folder/'package'/file)!=digest(dest/file):
            raise ValueError(f"Package mismatch at {dest/file}")


def install_package(folder):
    target=ROOT/'Assets/StreamingAssets/Regions'
    for file in ("ParisStreetVision.bin","ParisStreetVision.idx","ParisStreetSources.tsv","ParisStreetBoundary.json"):
        subprocess.run(['install','-m','644',folder/'package'/file,target/file],check=True)
    check_package(folder,target)
    with (folder/'build.log').open('w') as log:
        subprocess.run(['./Tools/mac.sh','build'],cwd=ROOT,stdout=log,stderr=subprocess.STDOUT,check=True)
    subprocess.run(['codesign','--verify','--strict',APP],check=True)
    check_package(folder,APP/'Contents/Resources/Data/StreamingAssets/Regions')


def player_slot(lock,pid):
    # Publish the complete shlock-format PID atomically. A hard link never
    # replaces an existing owner, even when several waiters wake together.
    # Delegate stale-lock detection to shlock, as Tools/mac.sh does.
    ticket=lock.with_name(lock.name+'.'+pid)
    ticket.write_text(pid+'\n')
    try:
        try:
            os.link(ticket,lock)
            return True
        except FileExistsError:
            return subprocess.call(['/usr/bin/shlock','-p',pid,'-f',str(lock)])==0
    finally:
        ticket.unlink(missing_ok=True)


def pair(folder,installed=False,build=False,render=True,include_shops=False):
    # Keep the assembly constant across both sides, using the same gate as
    # Tools/mac.sh. Never replace an active build, benchmark or open game.
    lock=ROOT/'Build/.tidehaven-exclusive.lock'
    pid=str(os.getpid())
    while True:
        if player_slot(lock,pid):
            if not (ROOT/'Build/.tidehaven-editor.lock').exists() and subprocess.run(
                    ['pgrep','-x','Tidehaven'],stdout=subprocess.DEVNULL).returncode==1:
                break
            if lock.exists() and lock.read_text().strip()==pid:
                lock.unlink()
            time.sleep(.35)
            continue
        # Wake alongside the other player QA queues when the current run
        # releases the app. Polling can miss every gap between such runs.
        try:
            with lock.open() as gate, closing(select.kqueue()) as queue:
                event=select.kevent(gate.fileno(), filter=select.KQ_FILTER_VNODE,
                    flags=select.KQ_EV_ADD|select.KQ_EV_ONESHOT,
                    fflags=select.KQ_NOTE_DELETE|select.KQ_NOTE_RENAME)
                queue.control([event],0,0)
                if lock.exists():queue.control(None,1,10)
        except FileNotFoundError:
            pass
    try:
        if build:
            install_package(folder)
        if render:
            region=APP/'Contents/Resources/Data/StreamingAssets/Regions'
            if installed:
                check_package(folder,region)
            signature=digest(ASSEMBLY)
            for route in ([folder,folder/'shops'] if include_shops else [folder]):
                capture(route,True)
                capture(route,False,installed)
                if digest(ASSEMBLY)!=signature:
                    raise RuntimeError('Player changed between the camera passes')
            if include_shops and (folder/'growth/growth-manifest.json').exists():
                old=F/'release'
                with (folder/'growth/baseline-integrity.log').open('w') as log:
                    subprocess.run(['shasum','-a','256','-c','stage.sha256'],cwd=old,stdout=log,check=True)
                capture(folder/'growth',True,reference=old)
                capture(folder/'growth',False,installed)
                if digest(ASSEMBLY)!=signature:
                    raise RuntimeError('Player changed during the new views')
            if installed:
                check_package(folder,region)
    finally:
        if lock.exists() and lock.read_text().strip()==pid:
            lock.unlink()


def verify(folder,baseline=False,reference=None):
    out=folder/('before' if baseline else 'after')
    log=(out/'player.log').read_text()
    if ('Paris street survey finished' not in log or
          re.search(r'Exception:|street package missing|StreetVisionParis (disabled|fallback)|Native Crash Reporting',log)):
        raise RuntimeError('Survey did not complete cleanly')
    if not baseline or reference is not None:
        report=re.search(r'StreetVisionParis records (\d+) central (\d+) buildings (\d+) checked=True',log)
        if not report or int(report[1])!=sum(1 for _ in ((reference or folder)/PACKAGE).open()):
            raise RuntimeError('Wrong survey loaded')
        print(report[0])
    pattern=r'^Paris street capture (\S+) (\S+) \(([^)]+)\) \(([^)]+)\) ([0-9.]+) ready=(\d+) built=(\d+)'
    checks=[]
    poses=json.loads((folder/'poses.json').read_text())
    for r,m in zip(poses,re.findall(pattern,log,re.M),strict=True):
        name,k,raw,angles,fov,ready,built=m
        if (r['key'],r['site'])!=(name,k):
            raise ValueError(name)
        delta=np.subtract(r['aim'],r['eye'])
        dx,dz,dy=delta
        desired=np.degrees([-np.arctan2(dy,np.hypot(dx,dz)),np.arctan2(dx,dz),0])
        error=np.max(abs((np.fromstring(angles,sep=',')-desired+180)%360-180))
        pos=np.max(abs(np.array(r['eye'])[[0,2,1]]-np.fromstring(raw,sep=',')))
        game=out/f'game-{name}.png'
        shot=cv2.imread(str(game),0)
        if error>.04 or pos>.02 or abs(float(fov)-r['fov'])>.001 or shot.shape!=(960,1440) or shot.std()<10:
            raise ValueError((name,error,pos,shot.shape,shot.std()))
        checks.append(dict(key=name,site=k,deg=error,metres=pos,ready=int(ready)>=96,built=int(built),
                           photo=digest(folder/f'photo-{name}.jpg'),capture=digest(game)))
    save(out/'checks.json',checks)
    if any(not c['ready'] for c in checks):
        raise RuntimeError('Some target meshes were not built')
    print(len(checks),'photos',sum(v['ready'] for v in checks),'ready',log.split('Paris street survey finished')[-1].splitlines()[0])


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('folder',type=Path)
    p.add_argument('action',choices=['route','before','after','verify','pair'])
    p.add_argument('--arr',type=int,nargs='+',default=list(range(1,21)))
    p.add_argument('--both',action='store_true')
    p.add_argument('--installed',action='store_true')
    p.add_argument('--build',action='store_true',help="Install a verified stage and build the shared app before the pair")
    p.add_argument('--build-only',action='store_true')
    p.add_argument('--include-shops',action='store_true')
    p.add_argument('--match',type=Path)
    a=p.parse_args()
    folder=a.folder.resolve()
    if a.action=='route':
        same_route(folder,a.match) if a.match else routes(folder,a.arr,a.both)
    elif a.action=='pair':
        build=a.build or a.build_only
        if build:
            with (folder/'install-integrity.log').open('w') as log:
                subprocess.run(['shasum','-a','256','-c','stage.sha256'],cwd=folder,stdout=log,check=True)
        pair(folder,a.installed or build,build,not a.build_only,a.include_shops)
    elif a.action=='verify':
        verify(folder)
    else:
        capture(folder,a.action=='before',a.installed)
