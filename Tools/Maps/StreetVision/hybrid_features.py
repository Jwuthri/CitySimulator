"""Propose opening changes from the primary. Check each in another panorama.
Triangulated changes need a separate pair agreeing on sign and magnitude.
"""
from hybrid_stereo import P, M, CACHE, H, read, save, digest, correlation
import numpy as np
import cv2
from collections import Counter
from scipy.ndimage import gaussian_filter1d
from copy import deepcopy
from hybrid_sweep import band,sweep

def prior(wall,level):
    row=wall['rows'][level]
    h=row['top']-row['bottom']
    sill=row['bottom']+h*dict(short=.24,tall=.105).get(row['shape'],.16)
    head=row['top']-(.59 if level==len(wall['rows'])-1 else .44)
    return [dict(original=i,x=x,w=w/wall['width'],sill=sill,head=head,
                 arch=min(w*.35,(head-sill)*.28) if row['shape']=='arched' else 0.,
                 crown=row['crown'],shutters=row['shutters'],guard=row['rail'],
                 depth=.88 if row['rail']=='projecting' else .324,recess=0.)
            for i,(x,w) in enumerate(zip(row['x'],row['w'],strict=True))]

def maps(photo):
    light=cv2.GaussianBlur(photo.astype('f'),(0,0),1.12)
    dx=cv2.Sobel(light,-1,1,0)/8
    dy=cv2.Sobel(light,-1,0,1)/8
    def edge(g):
        return cv2.GaussianBlur(np.minimum(abs(g),24),(0,0),2.2)
    return light,edge(dx),edge(dy)

def rect(b,W):
    return np.rint(np.array([(b['x']-b['w']/2)*W,b['sill'],(b['x']+b['w']/2)*W,b['head']])*P).astype(int)

def score(m,b,W):
    a,y,z,t=rect(b,W)
    gray,dx,dy=m
    rise=b['arch']*P
    cut=slice(y+6,t-max(7,int(rise)))
    # Jamb continuity and the contrast of the inside with the adjacent pier.
    sides=np.mean([dx[cut,a],dx[cut,z]],axis=1)
    dark=.5*(gray[cut,max(0,a-12):a].mean()+gray[cut,z:z+12].mean())-gray[cut,a+3:z-3].mean()
    lintel=arc(m,b,W,b['arch'])
    bottom=dy[y,a+3:z-3].mean()
    return float(.68*sides.mean()+.32*sides.min()+.30*lintel+.25*bottom+.048*np.clip(dark,-40,55))

def arc(m,b,W,rise):
    a,y,z,t=rect(b,W)
    x=np.arange(a,z+1)
    yy=t-np.rint(P*rise*(1-np.sqrt(np.maximum(0,1-(2*(x-a)/(z-a)-1)**2)))).astype(int)
    vals=m[2][yy,x]
    n=max(2,len(vals)//4)
    return float(.67*vals.mean()+.33*min(vals[:n].mean(),vals[-n:].mean()))

def locate(m,b,W):
    a,y,z,t=rect(b,W)
    gray,dx,dy=m
    low=y+10;hi=t-max(10,round(b['arch']*P))
    vertical=dx[low:hi].mean(0)
    left=np.arange(max(6,a-23),a+21)
    right=np.arange(z-20,min(z+24,dx.shape[1]-6))
    u,v=left[:,None],right[None,:]
    w=z-a
    cost=vertical[u]+vertical[v]-.003*((u-a)**2+(v-z)**2)-.008*(v-u-w)**2
    cost[(v-u<max(P*.68,.72*w))|(v-u>1.32*w)]=-1e6
    i,j=np.unravel_index(cost.argmax(),cost.shape)
    l,r=left[i],right[j]
    return dict(b,x=float((l+r)/(2*P*W)),w=float((r-l)/(P*W)))

def fine_detail(m,b,W,kind):
    l,base,r,top=rect(b,W)
    light,dx,dy=m
    if kind=='shutters':
        slats=[]
        for a,z in [(max(0,l-31),l-5),(r+5,r+31)]:
            q=light[base+9:top-12,a:z]
            if q.shape[1]<10:return 0.
            v=q.mean(1)
            residual=v-gaussian_filter1d(v,2.8)
            slats.append(min(np.std(residual),np.mean(abs(np.diff(v)))*1.6))
        return min(slats)
    if kind=='ledge':
        band=dy[top+4:top+18,max(l-10,0):r+10]
        return np.max(band.mean(1))
    if kind=='balcony':
        # A projecting slab requires a rail extending past both jambs,
        # vertical ironwork, and an edge near the base.
        x=max(0,l-16);z=r+16
        g=light[base-12:base+round(.92*P),x:z]
        bar=np.max((g<104).mean(1))
        pickets=(np.mean(abs(np.diff(g,axis=1))>13,axis=1)>.21).mean()
        slab=dy[base-16:base+6,x:z].mean(1).max()
        return min(bar/.74,pickets/.19,slab/6)
    raise ValueError(kind)

def fit(s,registration):
    k=s['key'];wall=s['wall'];W=wall['width']
    assert registration['key']==k and s['held']==registration['held']
    assert registration['primary']==s['source']['id'] and s['held'] not in registration['source_hashes']
    path=CACHE/(k+'.npz')
    assert digest(path)==registration['cache_sha']
    accepted=sorted([t for t in registration['trials'] if t['accepted']],key=lambda t:-t['coverage'])
    assert all(t['id'] in s['alternates'] and t['id']!=s['held'] for t in accepted)
    data=np.load(path)
    ref=data['primary']
    first=maps(ref)
    checks=[(maps(data[t['id']]),correlation(ref,data[t['id']]),t['id']) for t in accepted]
    clouds=[data['cloud'+t['id']] for t in accepted]
    grays=[band(data[t['id']]) for t in accepted]
    primary=band(ref)
    events=[]
    rejected=Counter()
    def validate(b):
        l,y,r,t=rect(b,W)
        opts=[(float(c[y:t,l:r].mean()),idx) for idx,(_,c,_) in enumerate(checks)]
        if not opts:return None
        confidence,i=max(opts)
        if confidence<.19:return None
        return i
    def change(feature,b,new,idx,baseline,support):
        events.append(dict(level=j,feature=feature,original=new['original'],x=new['x'],
               check=checks[idx][2],before=baseline,after=support))
        b.update(new)
    # A vertical grid repeated on multiple storeys provides candidates for
    # missing openings. Keep the existing columns and avoid merging shops.
    original=[prior(wall,j) for j in range(len(wall['rows']))]
    dense=max(original,key=len)
    rows=[]
    for j,(row,old) in enumerate(zip(wall['rows'],original,strict=True)):
        bays=deepcopy(old)
        for b in bays:
            proposal=locate(first,b,W)
            i=validate(proposal)
            if i is None:
                rejected['no_local_agreement']+=1
                continue
            check=checks[i][0]
            def gain(m):return score(m,proposal,W)-score(m,b,W)
            def fits(q):
                return all(other is b or (abs(q['x']-other['x'])-.5*(q['w']+other['w']))*W>.29 for other in bays)
            if fits(proposal) and gain(first)>.47 and gain(check)>.29:
                change('jambs',b,proposal,i,score(check,b,W),score(check,proposal,W))
            else:rejected['jambs']+=1
        if len(old)<len(dense):
            for col in dense:
                nearest=min(old,key=lambda b:abs(col['x']-b['x']))
                prop=locate(first,dict(nearest,x=col['x'],w=col['w']),W)
                if any((abs(prop['x']-b['x'])-.5*(prop['w']+b['w']))*W<.48 for b in bays):continue
                i=validate(prop)
                if i is None:continue
                m=checks[i][0]
                def evidence(m):
                    a,y,z,t=rect(prop,W)
                    q=m[0][y+5:t-5]
                    return min(q[:,max(0,a-16):a].mean(),q[:,z:z+16].mean())-q[:,a+2:z-2].mean()
                if min(score(first,prop,W),score(m,prop,W))>5.2 and min(evidence(first),evidence(m))>5:
                    new={}
                    change('extra_bay',new,prop,i,0,score(m,prop,W))
                    bays.append(new)
                else:rejected['extra_bay']+=1
        bays.sort(key=lambda b:b['x'])
        for b in bays:
            i=validate(b)
            if i is None:continue
            check=checks[i][0]
            # Snap paired jambs to repeated 3D points. Hold the check view
            # entirely outside the track set for each proposal.
            if len(clouds)>1:
                train=next(n for n in range(len(clouds)) if n!=i)
                x,y,d,err=clouds[train].T
                ok=(y>b['sill'])&(y<b['head']-b['arch'])&(abs(d)<.25)&(err<.034)
                ends=[]
                for end in [-1,1]:
                    target=(b['x']+end*.5*b['w'])*W
                    sel=ok&(abs(x-target)<.245)
                    if sel.sum()<3 or np.ptp(y[sel])<.38:break
                    grid=np.linspace(target-.21,target+.21,39)
                    weights=np.exp(-.5*((grid[:,None]-x[sel])/.058)**2)
                    peaks=weights.sum(axis=1)*np.exp(-.5*((grid-target)/.195)**2)
                    ends.append(grid[peaks.argmax()])
                if len(ends)==2 and .74<ends[1]-ends[0]<2.52:
                    prop=dict(b,x=sum(ends)/2/W,w=(ends[1]-ends[0])/W)
                    clear=all(b is o or W*(abs(prop['x']-o['x'])-(prop['w']+o['w'])/2)>.26 for o in bays)
                    if clear and min(score(m,prop,W)-score(m,b,W) for m in (first,check))>.10:
                        change('stereo_jambs',b,prop,i,score(check,b,W),score(check,prop,W))
                        events[-1].update(fit=checks[train][2],edges_m=ends)
                    else:rejected['stereo_jambs']+=1
            # Refine floor-to-ceiling French windows, segmental heads and trim.
            a,y,z,t=rect(b,W)
            dy=first[2][:,a+3:z-3].mean(1)
            def position(p,lo,hi):
                ys=np.arange(max(p-16,round(lo*P)),min(p+17,round(hi*P)))
                return float(ys[(dy[ys]-.01*(ys-p)**2).argmax()]/P) if len(ys) else p/P
            bottom=row['bottom'];top=row['top']
            for field,val in [('sill',position(y,bottom+.14,bottom+.85)),('head',position(t,top-.9,top-.31))]:
                prop=dict(b,**{field:val})
                if prop['head']-prop['arch']-prop['sill']<.92:continue
                if min(score(m,prop,W)-score(m,b,W) for m in [first,check])>.31:
                    label='french_window' if field=='sill' and val-bottom<.27 else field
                    change(label,b,prop,i,score(check,b,W),score(check,prop,W))
                else:rejected[field]+=1
            if not b['arch']:
                rises=np.arange(.17,min(.79,b['w']*W*.49,(b['head']-b['sill'])*.35),.065)
                if len(rises):
                    rise=max(rises,key=lambda h:arc(first,b,W,h))
                    if all(arc(m,b,W,rise)>1.19*arc(m,b,W,0)+.54 for m in (first,check)):
                        change('arch',b,dict(b,arch=rise),i,arc(check,b,W,0),arc(check,b,W,rise))
                    else:rejected['arch']+=1
            for feature,field,prior_value,threshold,value in [('ledge','crown','plain',7.1,'ledge'),
                    ('shutters','shutters','none',3.6,'ivory'),('balcony','guard','guards',1.,'projecting')]:
                if b[field]!=prior_value:continue
                strength=min(fine_detail(m,b,W,feature) for m in (first,check))
                if strength>threshold:
                    prop=dict(b,**{field:value})
                    if feature=='balcony':prop['depth']=.88
                    change(feature,b,prop,i,threshold,strength)
                else:rejected[feature]+=1
            # Relative depth against local masonry, checked by another stereo
            # pair. Keep the original return if geometric uncertainty is high.
            def relief(q):
                x,y,d,err=q.T
                u=abs(x-b['x']*W);w=b['w']*W*.5
                band=(y>b['sill']+.12)&(y<b['head']-b['arch'])&(err<.036)
                pane=d[band&(u<w*.91)]
                pier=d[band&(u>w+.06)&(u<w+.55)]
                if min(len(pane),len(pier))<4:return None
                if max(np.std(pane),np.std(pier))>.17:return None
                return np.median(pier)-np.median(pane)
            ds=[(idx,d) for idx,q in enumerate(clouds) if (d:=relief(q)) is not None]
            if len(ds)>=2:
                (u,d1),(v,d2)=ds[:2]
                # Calibrated points include the frame as well as the pane.
                recess=float(np.clip(d1,.08,.149))
                if d1>.036 and d2>.036 and abs(d1-d2)<.08 and abs(recess-d2)+.008<abs(.136-d2):
                    change('recess',b,dict(b,recess=recess),v,abs(.136-d2),abs(recess-d2))
                    events[-1].update(fit=checks[u][2],stereo_m=[d1,d2])
                else:rejected['recess']+=1
            # Recover dense parallax even when the corner tracker sees little
            # texture in the frame. Select the first coherent source, and
            # require a distinct registered camera to confirm the proposal.
            if len(grays)>1:
                for rail in [False,True]:
                    if rail and b['guard'] not in ('guards','projecting'):continue
                    if not rail and b['recess']:continue
                    candidates=[]
                    for idx,(g,t) in enumerate(zip(grays,accepted)):
                        d=sweep(primary,g,np.array(registration['eye']),np.array(t['eye']),b,W,rail)
                        if d is not None:candidates.append((idx,d))
                    if len(candidates)<2:continue
                    (u,d),(v,ch)=candidates[:2]
                    if rail:
                        before=b['depth']-.17
                        lo,hi=(.40,.86) if b['guard']=='projecting' else (.065,.30)
                        z=float(np.clip(d,lo,hi))
                        proposal=dict(b,depth=z+.17)
                        name='rail_projection'
                    else:
                        before=-.136
                        lo,hi=-.149,-.081
                        z=float(np.clip(d,lo,hi))
                        proposal=dict(b,recess=-z)
                        name='pane_recess'
                    if (lo-.045<ch<hi+.045 and lo-.045<d<hi+.045 and abs(d-ch)<.074
                            and abs(z-ch)+.014<abs(before-ch)):
                        change(name,b,proposal,v,abs(before-ch),abs(z-ch))
                        events[-1].update(fit=checks[u][2],stereo_m=[d,ch])
                    else:rejected[name]+=1
        # Pool relative measurements within a course when single bays have
        # too few corners. Two disjoint secondary views must support the same
        # relief on multiple openings. Estimate the signed offset locally to
        # cancel a slow drift of the registered masonry plane.
        def row_relief(q):
            x,y,d,err=q.T
            shifts={}
            for n,bay in enumerate(bays):
                u=abs(x-bay['x']*W);w=bay['w']*W*.5
                support=(y>bay['sill']+.1)&(y<bay['head']-bay['arch'])&(err<.039)&(abs(d)<.33)
                glass=d[support&(u<w*.95)]
                wall_d=d[support&(u>w+.025)&(u<w+.68)]
                if min(len(glass),len(wall_d))>=3:
                    shifts[n]=np.median(wall_d)-np.median(glass)
            return shifts
        if len(clouds)>=2:
            a,c=map(row_relief,clouds[:2])
            common=sorted(set(a)&set(c))
            if len(common)>=2:
                d1,d2=[float(np.median([v[n] for n in common])) for v in (a,c)]
                z=float(np.clip(d1,.08,.149))
                if min(d1,d2)>.022 and abs(d1-d2)<.075 and abs(z-d2)+.012<abs(.136-d2):
                    for n in common:
                        b=bays[n]
                        if b['recess'] or min(a[n],c[n])<.01 or abs(z-c[n])>=abs(.136-c[n]):continue
                        change('course_recess',b,dict(b,recess=z),1,abs(.136-c[n]),abs(z-c[n]))
                        events[-1].update(fit=checks[0][2],stereo_m=[d1,d2])
        rows.append(dict(bottom=row['bottom'],top=row['top'],bays=bays,depth=1.016 if row['rail']=='continuous' else 0))
    for row in rows:
        edge=0
        for b in row['bays']:
            assert edge<=b['x']-.5*b['w'] and b['x']+.5*b['w']<1
            edge=b['x']+.5*b['w']
            assert row['bottom']<b['sill']<b['head']-b['arch']<=b['head']<row['top']
    result=dict(stereo=True,key=wall['key'],rows=rows,ground=wall['ground'],
         left=[o['left'] for o in wall['openings']],right=[o['right'] for o in wall['openings']])
    report=dict(key=k,primary=registration['primary'],validation_views=[t['id'] for t in accepted],
                points=sum(map(len,clouds)),events=events,rejected=rejected,summary=Counter(e['feature'] for e in events))
    return result,report

if __name__=='__main__':
    fits=[];reports=[]
    for s,r in zip(read(H/'sites.json'),read(M/'pairs.json'),strict=True):
        f,d=fit(s,r)
        fits.append(f);reports.append(d)
        print(s['key'],d['points'],dict(d['summary']))
    save(M/'fits.json',fits)
    save(M/'selection.json',reports)
    print(sum(d['points'] for d in reports),sum((d['summary'] for d in reports),Counter()))
