"""Local Beaux-Arts player pilot. Run with the StreetVision Python environment."""
import os, subprocess, sys, time, json, re
from contextlib import contextmanager
from draw import ROOT, D, C, save, digest
from paris_qa import player_slot, check_package, APP, ASSEMBLY

H=D/'Hybrid'
CITY=ROOT/'Build/StreetVisionParis/citywide'
H.mkdir(exist_ok=True)

@contextmanager
def single_player():
    lock=ROOT/'Build/.tidehaven-exclusive.lock'
    pid=str(os.getpid())
    while not player_slot(lock,pid):
        # Wake at release alongside the other benchmark queues.
        import select
        from contextlib import closing
        try:
            with lock.open() as gate, closing(select.kqueue()) as queue:
                event=select.kevent(gate.fileno(),filter=select.KQ_FILTER_VNODE,
                    flags=select.KQ_EV_ADD|select.KQ_EV_ONESHOT,
                    fflags=select.KQ_NOTE_DELETE|select.KQ_NOTE_RENAME)
                queue.control([event],0,0)
                if lock.exists():queue.control(None,1,10)
        except FileNotFoundError:
            pass
    try:
        if (ROOT/'Build/.tidehaven-editor.lock').exists() or subprocess.call(['pgrep','-x','Tidehaven'])!=1:
            raise RuntimeError('Player busy')
        yield
    finally:
        if lock.exists() and lock.read_text().strip()==pid:
            lock.unlink()

def build():
    check_package(CITY,ROOT/'Assets/StreamingAssets/Regions')
    with single_player(),(H/'build.log').open('w') as log:
        subprocess.run(['./Tools/mac.sh','build'],cwd=ROOT,stdout=log,stderr=subprocess.STDOUT,check=True)
        subprocess.run(['codesign','--verify','--strict',APP],check=True)
        check_package(CITY,APP/'Contents/Resources/Data/StreamingAssets/Regions')

if __name__=='__main__' and sys.argv[1]=='build':
    build()

def verify(out):
    import numpy as np
    import cv2
    log=(out/'player.log').read_text()
    route=json.loads((out/'route.json').read_text())
    if 'Paris street survey finished' not in log or re.search(r'Exception:|street package missing|StreetVisionParis (disabled|fallback)|Native Crash Reporting',log):
        raise RuntimeError('Player failed '+str(out))
    pattern=r'^Paris street capture (\S+) (\S+) \(([^)]+)\) \(([^)]+)\) ([0-9.]+) ready=(\d+) built=(\d+)'
    checks=[]
    for p,m in zip(route['shots'],re.findall(pattern,log,re.M),strict=True):
        name,k,raw,angles,fov,ready,built=m
        assert (p['key'],p['site'])==(name,k)
        eye=[p['eye'][a] for a in 'xyz']
        dx,dy,dz=np.subtract([p['aim'][a] for a in 'xyz'],eye)
        desired=np.degrees([-np.arctan2(dy,np.hypot(dx,dz)),np.arctan2(dx,dz),0])
        err=np.max(abs((np.fromstring(angles,sep=',')-desired+180)%360-180))
        pos=np.max(abs(np.array(eye)-np.fromstring(raw,sep=',')))
        if err>.04 or pos>.02 or abs(float(fov)-p['fov'])>.001 or int(ready)<96:
            raise ValueError((name,err,pos,ready))
        check=dict(key=name,site=k,deg=err,metres=pos,built=int(built))
        if not route['timingOnly']:
            game=out/f'game-{name}.png'
            frame=cv2.imread(str(game),0)
            assert frame.shape==(960,1440) and frame.std()>2
            check['capture']=digest(game)
        checks.append(check)
    save(out/'checks.json',checks)

def run(mode,repeat):
    sites=json.loads((H/'sites.json').read_text())
    ids={s['key']:s['wall']['key'] for s in sites}
    out=H/(mode+repeat)
    out.mkdir(exist_ok=True)
    def xyz(v):
        return dict(x=v[0],y=v[2],z=v[1])
    poses=json.loads((H/'poses.json').read_text())
    shots=[dict(key=p['key'],site=ids[p['site']],eye=xyz(p['eye']),aim=xyz(p['aim']),fov=p['fov'])
           for p in poses if not repeat or p['key'].endswith('-street')]
    folder=C/'Hybrid'/mode
    save(out/'route.json',dict(shots=shots,walls=list(ids.values()),materials=str(folder),
                               flat=mode=='projection',timingOnly=bool(repeat)))
    args=['./Tools/mac.sh','play','--no-build','--foreground','-atlasQA','-streetVisionQA',
          '-parisStreetCapture','-screen-fullscreen','0','-screen-width','1440','-screen-height','960',
          '-runInBackground','-logFile',str(out/'player.log')]
    if mode!='current':
        args.append('-streetMaterialPilot')
        n=16 if mode=='projection' else 32
        save(out/'surfaces.json',[digest(folder/f'surface-{i}.png') for i in range(n)])
    signature=digest(ASSEMBLY)
    if mode!='current' or repeat:
        if signature!=(H/'current/assembly.sha256').read_text():
            raise RuntimeError('Re-run current first to match the installed player')
    with (out/'launch.log').open('w') as stream:
        if repeat:
            import psutil
            samples=[]
            with subprocess.Popen(args,cwd=ROOT,stdout=stream,stderr=subprocess.STDOUT) as player:
                proc=psutil.Process(player.pid)
                log=out/'player.log'
                while player.poll() is None:
                    if log.exists() and 'Paris street FPS' in log.read_text(errors='replace'):
                        try:
                            samples.append(proc.memory_info().rss)
                        except psutil.NoSuchProcess:
                            break
                    time.sleep(.10)
                if player.wait()!=0:
                    raise RuntimeError('Benchmark failed')
            save(out/'rss.json',samples)
        else:
            subprocess.run(args,cwd=ROOT,check=True,stdout=stream,stderr=subprocess.STDOUT)
    assert digest(ASSEMBLY)==signature
    (out/'assembly.sha256').write_text(signature)
    verify(out)
    print(out,'verified',flush=True)

if __name__=='__main__' and sys.argv[1]!='build':
    with single_player():
        subprocess.run(['codesign','--verify','--strict',APP],check=True)
        check_package(CITY,APP/'Contents/Resources/Data/StreamingAssets/Regions')
        for arg in sys.argv[1:]:
            mode,_,repeat=arg.partition('-')
            assert mode in ('current','projection','hybrid')
            run(mode,'-'+repeat if repeat else '')
