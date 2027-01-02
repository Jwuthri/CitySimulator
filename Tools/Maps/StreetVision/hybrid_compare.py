"""Assemble the repeated same-camera, same-player Beaux-Arts benchmark."""
from hybrid_replay import H,J,T,read,save,digest,frozen,verify
from pathlib import Path
import numpy as np
import re,csv
from collections import Counter

def outlines(p,s,changes=False):
    """Project fitted wall openings onto the saved panorama pinhole, without nudging."""
    from project import basis
    l=np.array(s['left']);d=np.subtract(s['right'],l)
    direction=np.array([d[1],-d[0]])/s['width']
    rotation=basis(np.subtract(p['aim'],p['eye']))
    focal=480/np.tan(np.radians(p['fov']*.5))
    paths=[]
    for index,row in enumerate(s['fit']['rows']):
        if changes:
            from hybrid_features import prior
            initial=prior(s['wall'],index)
        for b in row['bays']:
            if changes and b in initial:continue
            a=b['x']-b['w']*.5
            end=b['x']+b['w']*.5
            y=b['sill'];top=b['head']
            pts=[(a,y),(end,y)]
            if b['arch']>0:
                pts.extend((b['x']+b['w']*.5*np.cos(theta),top+b['arch']*(np.sin(theta)-1))
                           for theta in np.linspace(0,np.pi,11))
            else:pts.extend([(end,top),(a,top)])
            xyz=np.array([np.r_[l+d*u+.17*direction,h] for u,h in pts])
            q=(xyz-p['eye'])@rotation.T
            if (q[:,2]>.11).all():
                uv=np.array([720,480])+focal*q[:,:2]*[1,-1]/q[:,2:3]
                if (uv.max(0)>0).all() and (uv.min(0)<[1440,960]).all():
                    paths.append('M'+'L'.join('%.1f,%.1f'%tuple(pt) for pt in uv)+'Z')
    return ''.join(paths)

def compare(repeats=('', '-2'),geometry=False):
    root=H/'Stereo' if geometry=='stereo' else H/'Geometry' if geometry else J
    modes=('refined','fitted') if geometry else ('original','refined')
    route=frozen()
    assembly=set()
    devices=set()
    checks=[]
    results={}
    for mode in modes:
        ms=[]
        mem=[]
        rss=[]
        runs=[]
        for suffix in repeats:
            d=root/(mode+suffix)
            meta=read(d/'route.json')
            assert meta['shots']==[s for s in route['shots'] if not suffix or s['key'].endswith('-street')]
            assert meta['walls']==route['walls']
            assert meta.get('stream',False)==(mode!='original')
            if mode!='original':
                assert meta['tiles']==read(T/'tiles.json')
                files=read(d/'maps.json')
                assert len(files)==36 and all(digest(T/f)==sig for f,sig in files.items())
            assembly.add((d/'assembly.sha256').read_text())
            log=(d/'player.log').read_text()
            assert '1440x960 GPU=' in log and 'sync=0 cap=-1 paced=False rate=0' in log
            assert not re.search('Shader error|Invalid texture|CopyTexture called|failed to load',log,re.I)
            devices.add(re.search(r'Paris street FPS (.+)',log)[1])
            if geometry:
                assert meta['auditFaces'] and files==read(J/'refined/maps.json')
                if mode=='fitted':assert meta['fits']==read(root/'fits.json')
                else:assert not meta.get('fits')
                records=re.findall(r'Street geometry (\S+) faces=(\d+) fitted=(True|False)',log)
                assert set(x[0] for x in records)==set(route['walls']) and len(records)==16
                assert all((x[2]=='True')==(mode=='fitted') for x in records)
                triangles={k:int(t) for k,t,_ in records}
            verify(d)
            if not suffix:checks.extend(read(d/'checks.json'))
            else:rss.extend(read(d/'rss.json'))
            rows=list(csv.DictReader((d/'times.csv').open()))
            expected=[(f'v{i:02}-street',str(j)) for i in range(1,17) for j in range(1,121)]
            assert [(r['view'],r['frame']) for r in rows]==expected
            times=np.array([float(r['ms']) for r in rows])
            assert np.all(times>0)
            ms.extend(times)
            memory=re.findall(r'Street memory (\S+) allocated=(\d+) reserved=(\d+) textures=(\d+) array=(\d+)',log)
            assert [m[0] for m in memory]==[e[0] for e in expected[::120]]
            mem.extend([m[1:] for m in memory])
            pages=re.findall(r'Street pages (\S+) loads=(\d+) ms=([0-9.]+)',log)
            assert len(pages)==(len(meta['shots']) if mode!='original' else 0)
            loads=[float(t) for _,n,t in pages if int(n)]
            runs.append(dict(run=d.name,fps=1000/times.mean(),p95=np.percentile(times,95),
                             upload_ms=float(re.search(r'Trial upload ms=([0-9.]+)',log)[1]),
                             pairs_loaded=sum(int(n) for _,n,_ in pages),switches=len(loads),
                             median_switch_ms=np.median(loads) if loads else 0,max_switch_ms=max(loads,default=0)))
            if geometry:runs[-1]['wall_triangles']=triangles
        m=np.array(mem,dtype=float)/2**20
        assert np.ptp(m[:,3])==0 and np.min(m[:,3])>0
        results[mode]=dict(frames=len(ms),fps=1000/np.mean(ms),mean_ms=np.mean(ms),p95_ms=np.percentile(ms,95),
                          allocated_MiB=np.median(m[:,0]),reserved_MiB=np.median(m[:,1]),array_MiB=np.median(m[:,3]),
                          rss_MiB=np.median(rss)/2**20 if rss else None,peak_rss_MiB=max(rss)/2**20 if rss else None,passes=runs)
    assert len(devices)==len(assembly)==1 and len(checks)==128
    refs=read(H/'references.json')
    for p in refs:p['photo']='../'+p['photo']
    walls=read(H/'sites.json')
    signs=Counter(t['key'] for t in read(J/'boards.json'))
    for i,(s,t) in enumerate(zip(walls,read(J/'alignment.json'),strict=True)):
        assert s['key']==t['key'] and s['held'] not in [t['primary']]+[x['id'] for x in t['trials']]
        from project import basis
        front=next(p for p in refs if p['site']==s['key'] and p['key'].endswith('-front'))
        eye=np.array(front['eye'])
        opts=[]
        shops=[o for o in s['wall']['openings'] if o['kind'] in ('display','shutter')]
        for op,slot in zip(shops,read(T/'tiles.json')[i]['signs'],strict=True):
            mid=(op['left']+op['right'])*.5
            xyz=np.r_[np.array(s['left'])*(1-mid)+np.array(s['right'])*mid,s['wall']['ground']-.38]
            x,y,z=basis(np.array(front['aim'])-eye)@(xyz-eye)
            fx,fy=.5+np.array([x/1.5,-y])/(2*z*np.tan(np.radians(front['fov']/2)))
            if z>0 and 0<fx<1:
                opts.append((slot<0,abs(fx-.5),fx,fy))
        centers=[[x,y] for _,_,x,y in sorted(opts)] or [[.5,.62]]
        s.update(registration=t,boards=signs[s['key']],centers=centers)
    stats=dict(assembly=assembly.pop(),device=devices.pop(),camera_checks=len(checks),
               max_deg=max(x['deg'] for x in checks),max_axis_m=max(x['metres'] for x in checks),
               blended=sum(s['registration']['secondary_weight']>.001 for s in walls),
               signs=sum(signs.values()),shops=sum(len(t['signs']) for t in read(T/'tiles.json')),results=results)
    if geometry:
        shapes=read(root/'fits.json')
        for s,fit in zip(walls,shapes,strict=True):
            assert s['wall']['key']==fit['key']
            s['fit']=fit
            s['oldWindows']=sum(len(r['x']) for r in s['wall']['rows'])
            s['newWindows']=sum(len(r['bays']) for r in fit['rows'])
        from hybrid_validation import compare as edge_test
        edge_test(root)
        stats['edges']=read(root/'edge-check.json')
        bykey={s['key']:s for s in walls}
        for p in refs:p['guide']=outlines(p,bykey[p['site']])
        stats['counts']={name:sum(s[name] for s in walls) for name in ('oldWindows','newWindows')}
        for r in results.values():
            r['max_detail_triangles']=[sum(t['wall_triangles'].values()) for t in r['passes']]
        if geometry=='stereo':
            for p in refs:p['changed']=outlines(p,bykey[p['site']],True)
            selected=read(root/'selection.json')
            totals=Counter()
            for s,d in zip(walls,selected,strict=True):
                assert s['key']==d['key'] and s['held'] not in d['validation_views']
                assert all(e['check'] in d['validation_views'] and
                    e['check']!=e.get('fit',d['primary']) for e in d['events'])
                s['changes']=d['summary']
                s['views']=len(d['validation_views'])+1
                totals.update(d['summary'])
            stats['stereo']=dict(changes=totals,points=sum(d['points'] for d in selected),
                 walls=sum(bool(d['events']) for d in selected),
                 pairs=sum(len(d['validation_views']) for d in selected))
            from hybrid_gallery import overview
            overview(root,walls,refs,stats)
            for e in stats['edges'].values():
                deltas=np.array([r['fitted']-r['refined'] for r in e['views']])
                samples=np.random.default_rng(2027).choice(deltas,(20000,len(deltas))).mean(1)
                e.update(delta=deltas.mean(),paired_interval=np.percentile(samples,[2.5,97.5]).tolist(),
                         unchanged=int((abs(deltas)<1e-6).sum()))
        print(stats['counts'])
    save(root/'results.json',stats)
    data=dict(stats=stats,walls=walls,poses=refs,refined=True,geometry=geometry)
    import json
    template=Path(__file__).with_name('hybrid_viewer.html').read_text()
    (root/'compare.html').write_text(template.replace('__DATA__',json.dumps(data,ensure_ascii=False).replace('</','<\\/')))
    print(json.dumps(stats,indent=2))

if __name__=='__main__':
    import sys
    compare(geometry='stereo' if '--stereo' in sys.argv else '--geometry' in sys.argv)
