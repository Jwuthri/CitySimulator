"""Frozen baseline and streamed-material comparison. Never overwrite Hybrid v1."""
from hybrid_bench import APP, ASSEMBLY, CITY, H, single_player, check_package, verify
from draw import ROOT, C, digest, save
import json, subprocess, sys, time, psutil
J=H/'Refined'
T=C/'Hybrid/refined'
J.mkdir(exist_ok=True)
T.mkdir(exist_ok=True)

def read(p):
    return json.loads(p.read_text())

def frozen():
    route=read(H/'hybrid/route.json')
    for i,d in enumerate(read(H/'hybrid/surfaces.json')):
        assert digest(C/'Hybrid/hybrid'/f'surface-{i}.png')==d
    for p in read(H/'references.json'):
        assert digest(H/p['photo'])==p['sha']
    assert len(route['walls'])==16 and len(route['shots'])==64
    return route

def run(tag,signature,geometry=False):
    mode,_,repeat=tag.partition('-')
    assert mode in (('refined','fitted') if geometry else ('original','refined'))
    route=frozen()
    root=H/'Stereo' if geometry=='stereo' else H/'Geometry' if geometry else J
    dest=root/tag
    dest.mkdir(exist_ok=True)
    route['timingOnly']=bool(repeat)
    if repeat:
        route['shots']=[p for p in route['shots'] if p['key'].endswith('-street')]
    if mode in ('refined','fitted'):
        route.update(stream=True,materials=str(T),tiles=read(T/'tiles.json'))
        assert [t['key'] for t in route['tiles']]==route['walls']
        save(dest/'maps.json',{f.name:digest(f) for f in sorted(T.glob('*.bc1'))})
    if geometry:
        prior=read(J/'refined/route.json')
        assert route['tiles']==prior['tiles'] and read(dest/'maps.json')==read(J/'refined/maps.json')
        route['auditFaces']=True
        if mode=='fitted':route['fits']=read(root/'fits.json')
    save(dest/'route.json',route)
    log=dest/'player.log'
    args=['./Tools/mac.sh','play','--no-build','--foreground','-atlasQA','-streetVisionQA',
          '-parisStreetCapture','-screen-fullscreen','0','-screen-width','1440','-screen-height','960',
          '-runInBackground','-logFile',str(log),'-streetMaterialPilot']
    samples=[]
    with (dest/'launch.log').open('w') as output, subprocess.Popen(args,cwd=ROOT,stdout=output,stderr=subprocess.STDOUT) as proc:
        player=psutil.Process(proc.pid)
        while proc.poll() is None:
            if log.exists() and 'Paris street FPS' in log.read_text(errors='replace'):
                try:
                    samples.append(player.memory_info().rss)
                except psutil.NoSuchProcess:
                    break
            time.sleep(.1)
        if proc.wait():
            raise RuntimeError(tag)
    assert signature==digest(ASSEMBLY)
    save(dest/'rss.json',samples)
    (dest/'assembly.sha256').write_text(signature)
    verify(dest)
    print(tag,'verified',flush=True)

if __name__=='__main__':
    frozen()
    geometry='stereo' if '--stereo' in sys.argv else '--geometry' in sys.argv
    root=H/'Stereo' if geometry=='stereo' else H/'Geometry' if geometry else J
    root.mkdir(exist_ok=True)
    with single_player():
        if 'build' in sys.argv:
            check_package(CITY,ROOT/'Assets/StreamingAssets/Regions')
            with (root/'build.log').open('w') as log:
                subprocess.run(['./Tools/mac.sh','build'],cwd=ROOT,stdout=log,stderr=subprocess.STDOUT,check=True)
        subprocess.run(['codesign','--verify','--strict',APP],check=True)
        check_package(CITY,APP/'Contents/Resources/Data/StreamingAssets/Regions')
        sig=digest(ASSEMBLY)
        for tag in sys.argv[1:]:
            if tag not in ('build','--geometry','--stereo'):
                run(tag,sig,geometry)
