"""Fit street-facing geometry to rectified photographs without per-site labels."""
import numpy as np,cv2
from scipy.ndimage import gaussian_filter1d as smooth,uniform_filter1d as box
from scipy.signal import find_peaks
from hybrid_replay import H,J,T,C,save,read,digest
from hybrid_sources import image
from hybrid_materials import gray
G=H/'Geometry'
U=C/'Hybrid/geometry'
P=42
G.mkdir(exist_ok=True)
U.mkdir(exist_ok=True)
cv2.setNumThreads(2)

def rectify(s):
    # Ground-up coordinates in an isotropic wall plane. Include the skyline.
    L,R=np.array(s['left']),np.array(s['right'])
    w=round(P*s['width'])
    x,y=np.meshgrid((np.arange(w)+.5)/w,(np.arange(28*P)+.5)/P)
    a=image(s['source']['id'],np.dstack((L+(R-L)*x[:,:,None],y)))
    # Reuse accepted additional views, without accessing the withheld photo.
    h=round(s['wall']['eave']*P)
    fused=cv2.imread(str(T/(s['key']+'-photo.png')))
    a[:h]=cv2.resize(fused,(w,h),interpolation=cv2.INTER_AREA)[::-1]
    lines=cv2.HoughLinesP(cv2.Canny(gray(a),38,89),1,np.pi/720,58,minLineLength=.26*w,maxLineGap=.025*w)
    slopes=[]
    if lines is not None:
        for x0,y0,x1,y1 in lines.reshape(-1,4):
            if abs(x1-x0)>w*.24 and abs(y1-y0)<.15*abs(x1-x0) and min(y0,y1)>P*3:
                slopes.append((y1-y0)/(x1-x0))
    slope=float(np.median(slopes)) if slopes else 0.
    a=cv2.remap(a,(x*w-.5).astype('f'),(y*P-.5+slope*(x-.5)*w).astype('f'),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
    return a,slope

def norm(a):
    return np.clip((a-np.median(a))/(np.std(a)+1e-6),-2.5,3)

def maxnear(score,x,delta,sigma):
    i=np.arange(max(0,round(x-delta)),min(len(score),round(x+delta)+1))
    return int(i[(score[i]-((i-x)/sigma)**2).argmax()])

def parse(s):
    a,slope=rectify(s)
    wall=s['wall']
    W=a.shape[1]
    light=gray(a).astype('f')
    b,g,r=cv2.split(a.astype('f'))
    dx=abs(cv2.Sobel(light,-1,1,0))/8
    dy=abs(cv2.Sobel(light,-1,0,1))/8
    # Trace a skyline from sky connected to the image top. Reject isolated
    # responses on sunlit stone by demanding a long horizontal course below.
    sky=((b-r>18)&(b>140)&(g>r+4))|(light>245)
    top=np.where((box(dy,7,axis=0)>5)|((light<211)&~sky),np.arange(len(light))[:,None],0).max(0)
    profile=smooth(np.minimum(dy,34).mean(1),1.15)
    upright=smooth(np.minimum(dx,25).mean(1),5)
    skyline=float(np.percentile(top,44))
    nominal=wall['eave']*P
    expected=np.clip(skyline-12,nominal*.76,nominal*1.33)
    roof=maxnear(norm(profile)-.4*norm(upright),expected,1.6*P,1.25*P)
    roof=int(np.clip(roof,nominal*.72,nominal*1.35))
    floorcount=len(wall['rows'])
    # Fit the number and positions of floor divisions by dynamic programming.
    # Strong continuous lintels and valleys in the vertical-edge signal are
    # better separators than short edges inside the panes.
    ys=np.arange(roof)
    strength=norm(profile[:roof])-.78*norm(upright[:roof])
    best=None
    for n in range(max(2,floorcount-1),floorcount+2):
        if not 1.85<(roof/P-3.8)/n<5.5:continue
        pitch=(roof-3.85*P)/n
        starts=np.arange(round(2.85*P),round(5.25*P))
        paths={int(t):(float(strength[t]-.85*((t/P-3.95)/.78)**2),[int(t)]) for t in starts}
        for j in range(1,n):
            nextpaths={}
            for t in range(round(roof-(n-j+.41)*pitch),round(roof-(n-j-.41)*pitch),2):
                opts=[(sc-((t-z-pitch)/(.33*pitch))**2,path) for z,(sc,path) in paths.items() if .63*pitch<=t-z<=1.46*pitch]
                if opts:
                    sc,path=max(opts)
                    nextpaths[t]=(float(sc+strength[t]),path+[t])
            paths=nextpaths
        for z,(sc,path) in paths.items():
            score=(sc-((roof-z-pitch*1.06)/(.34*pitch))**2)/n-.52*abs(n-floorcount)-.2*((pitch/P-3.35)/.78)**2
            if best is None or score>best[0]:best=score,path+[roof]
    bounds=best[1]
    # Each column votes for glass, shadow, and persistent jambs. A single
    # set of axes across floors keeps a closed shutter from erasing a bay.
    signals=[]
    for low,high in zip(bounds,bounds[1:]):
        band=slice(round(low+.22*(high-low)),round(high-.19*(high-low)))
        shadow=(light[band].mean(1,keepdims=True)-light[band]).mean(0)
        blue=(b[band]-r[band]).mean(0)
        ed=dx[band].mean(0)
        signals.append(smooth(.65*norm(shadow)+.37*norm(blue)+.38*norm(ed),P*.21))
    score=norm(np.mean(signals,axis=0))
    centers,_=find_peaks(score,distance=round(P*1.77),prominence=.46,height=-.12)
    centers=centers[(centers>.57*P)&(centers<W-.57*P)]
    old=max(len(row["x"]) for row in wall["rows"])
    inferred=False
    if len(centers)<max(2,old*.58) or len(centers)>old*1.5:
        prior=min(wall['rows'],key=lambda row:abs(len(row['x'])-old))
        centers=np.array([maxnear(score,x*W,P*.62,P*.5) for x in prior['x']])
        inferred=True
    # One partial bay near an end can be lost by peak suppression. Require
    # cross-floor evidence before admitting an additional end axis.
    med=np.median(np.diff(centers)) if len(centers)>1 else W
    for sign in (-1,1):
        extreme=centers[0] if sign<0 else centers[-1]
        estimate=extreme+sign*med
        if not .25*P<estimate<W-.25*P:continue
        loc=maxnear(score,estimate,.58*P,.61*P)
        if .47*P<loc<W-.47*P and score[loc]>.05:
            centers=np.sort(np.append(centers,loc))
    # Reject close pairs arising from edges of the same opening.
    centers=np.sort(centers)
    while len(centers)>1 and np.diff(centers).min()<1.55*P:
        k=np.diff(centers).argmin()
        centers=np.delete(centers,k+np.argmin(score[centers[k:k+2]]))
    return dict(s=s,photo=a,W=W,roof=roof,light=light,dx=dx,dy=dy,skyline=top,
                profile=profile,bounds=bounds,centers=centers,slope=slope,
                inferred=inferred,signals=signals)

def edges(profile,mid,span,lo,hi):
    """Find an edge pair with plausible width, including asymmetric jambs."""
    q=norm(smooth(profile,1.1))
    left=np.arange(max(int(lo),round(mid-.87*span)),max(int(lo),round(mid-.17*span)))
    right=np.arange(min(int(hi),round(mid+.17*span)),min(int(hi),round(mid+.87*span)))
    if not len(left) or not len(right):raise ValueError((mid,span,lo,hi))
    a,b=left[:,None],right[None,:]
    scores=q[a]+q[b]-((b-a-span)/(.32*span))**2-((a+b-2*mid)/(.51*span))**2
    i,j=np.unravel_index(np.argmax(scores),scores.shape)
    return int(left[i]),int(right[j])

def estimate(d):
    s=d['s'];wall=s['wall'];W=d['W'];eave=wall['eave']
    light=d['light'];dx=d['dx'];dy=d['dy']
    bounds=d['bounds'];centers=d['centers'];roof=bounds[-1]
    # Raw projected metres have a range ambiguity. Respect the mapped
    # envelope and keep the floor-to-street relation near the camera.
    ground=float(np.clip(bounds[0]/P,wall['ground']-.48,wall['ground']+.62))
    def z(y):return float(ground+(y-bounds[0])*(eave-ground)/(roof-bounds[0]))
    rows=[]
    audit=[]
    for j,(l,h) in enumerate(zip(bounds,bounds[1:])):
        pitch=h-l
        mid=slice(l+int(.22*pitch),h-int(.24*pitch))
        jambs=dx[mid].mean(0)
        top=eave if h==roof else z(h)
        bottom=z(l)
        belt=float(np.clip((d['profile'][l]-4)*.012,.0,.19))
        bays=[]
        ledges=[]
        for k,axis in enumerate(centers):
            lo=5 if k==0 else round((axis+centers[k-1])*.5)+4
            hi=W-5 if k==len(centers)-1 else round((axis+centers[k+1])*.5)-4
            if min(axis-lo,hi-axis)<.32*P:continue
            loc=maxnear(d['signals'][j],axis,.4*P,.34*P)
            loc=np.clip(loc,lo+.32*P,hi-.32*P)
            wide=np.clip(.44*(hi-lo),.90*P,1.65*P)
            wide=min(wide,(hi-lo)*.82)
            a,b=edges(jambs,loc,wide,lo,hi)
            if b-a<.68*P:
                a=max(lo,round(loc-.37*P));b=min(hi,round(loc+.37*P))
            m=(a+b)//2
            cross=dy[:,a+2:b-2].mean(1)
            q=norm(smooth(cross,.9))
            y=maxnear(q,l+.164*pitch,.131*pitch,.119*pitch)
            t=maxnear(q,h-.20*pitch,.144*pitch,.127*pitch)
            sill=float(np.clip(z(y),bottom+.123,top-.99))
            head=float(np.clip(z(t),sill+.85,top-(.43 if h==roof else .135)))
            # A fanlight has evidence on both curved returns and a raised
            # centre. Require the left and right halves to agree.
            def head_edge(start,stop):
                profile=smooth(dy[:,start:stop].mean(1),1.)
                return maxnear(norm(profile),t,.162*pitch,.122*pitch)
            n=max(3,(b-a)//5)
            side=[head_edge(a,a+n),head_edge(b-n,b)]
            apex=head_edge(m-n,m+n)
            arch=0.
            if apex-max(side)>.065*pitch and abs(side[0]-side[1])<.064*pitch:
                arch=float(min((apex-np.mean(side))*(eave-ground)/(roof-bounds[0]),.4*(b-a)/P,.36*(head-sill)))
            # Test a curved edge against the strongest straight lintel in
            # the same search strip. Both returns must support the arc.
            cols=np.arange(a,b)
            u=2.*(cols-a+.5)/(b-a)-1
            def arc_score(rise):
                yy=np.arange(max(l+10,t-11),min(t+12,h-2))[:,None]
                yy=yy-np.round(rise*(1-np.sqrt(1-u*u))).astype(int)
                evidence=np.minimum(dy[yy,cols],38)
                return float(np.max(np.mean(evidence,axis=1)))
            curved=max((arc_score(r),r) for r in range(6,max(8,min(31,(b-a)//2)),3))
            if curved[0]>max(11,arc_score(0)*1.17):
                arch=float(min(curved[1]*(eave-ground)/(roof-bounds[0]),.38*(head-sill)))
            elif arch and apex-max(side)<.08*pitch:arch=0.
            # Flanking horizontal slats, separate on each side.
            leaves=0
            for bit,start,stop in [(1,max(lo,a-25),a-3),(2,b+3,min(hi,b+25))]:
                if stop-start<6:continue
                strips=light[mid,start:stop]
                slats=strips.mean(1)
                peaks,_=find_peaks(abs(np.diff(slats)),distance=2,prominence=3.8)
                texture=float(np.std(slats-smooth(slats,2.4)))
                if len(peaks)>=len(slats)*.094 and texture>1.90 and np.mean(strips)<236:leaves|=bit
            # Resolve horizontal glazing bars, hoods, and pitched lintels.
            inner=cross[y+9:t-9]
            bars,_=find_peaks(smooth(inner,.75),distance=max(8,(t-y)//6),prominence=3.5)
            bars=int(np.clip(len(bars),1,4))
            headroom=top-head
            upper=dy[t+3:min(t+20,h),max(0,a-7):b+7]
            over=float(np.max(upper.mean(1))) if len(upper) else 0.
            cap=float(np.clip(over*.006,.06,.17)) if over>10 and headroom>.3 else 0.
            triangle=False
            if cap and headroom>.59:
                apexgrad=cross[t+4:t+22]
                if len(apexgrad)>7:triangle=bool(np.argmax(apexgrad)>8 and np.max(apexgrad)>17)
            trim=float(np.clip((jambs[a]+jambs[b])*.003,.024,.115))
            # Dark railing over a broad bright sill. Detect off-bay
            # continuation separately to distinguish projecting balconies.
            threshold=min(120,np.percentile(light[mid],65)*.61)
            lower=light[max(l,y-4):min(t,y+30),a+1:b-1]
            dark=(lower<threshold).mean(1)
            strong=np.flatnonzero(dark>.42)
            rail=float(np.clip((strong[-1]-strong[0]+3)/P,.19,.71)) if len(strong)>1 and dark.max()>.59 else 0.
            strip=light[l:min(l+int(.36*pitch),h),lo:hi]
            support=(strip<threshold).mean(1)
            band=np.flatnonzero(support>.47)
            # A balcony needs a rail extending outside both jambs and
            # distinct thin vertical ironwork underneath, not just shadow.
            above=light[l+3:l+int(.43*pitch),max(0,a-8):b+8]
            ink=(above<threshold)
            changes=np.mean(ink[:,1:]!=ink[:,:-1],axis=1)
            bars_visible=np.sum(changes>.19)>=5
            balcony=bool(len(band)>=6 and np.ptp(band)>.23*P and support.max()>.66 and
                         bars_visible and np.sum(ink.mean(1)>.72)>=2 and
                         np.percentile(above,75)-np.percentile(above,15)>53)
            # A projecting iron balcony can begin below the detected course.
            # Check for a broad dark top rail with repeated open gaps.
            panel=light[l-6:l+int(.49*pitch),lo:hi]
            edge_energy=np.mean(abs(np.diff(panel,axis=1))>22,axis=1)
            dark_rail=np.mean(panel<113,axis=1)
            if (dark_rail>.66).sum()>=6 and (edge_energy>.22).sum()>=14 and dark_rail.max()>.86:
                balcony=True
            if j==0 and (edge_energy>.13).sum()<8:balcony=False
            depth=float(np.clip(.48+len(band)*.018,.57,.99)) if balcony else 0.
            if balcony:rail=.89
            ledges.append(balcony)
            bays.append(dict(x=(a+b)/2/W,w=(b-a)/W,sill=sill,head=head,arch=arch,
                             ledge=cap,trim=trim,rail=rail,depth=depth,cross=bars,
                             leaves=leaves,pediment=triangle))
            audit.append(dict(level=j,px=[a,y,b,t],rail=rail,depth=depth,shutters=leaves))
        if not bays:raise ValueError(s['key'])
        # The rail of a continuous balcony also spans the piers.
        lower=light[l:l+int(.37*pitch)]
        piers=[round(W*(a['x']+b['x'])/2) for a,b in zip(bays,bays[1:])]
        shared=False
        if piers:
            pier_dark=np.column_stack([(lower[:,x-5:x+5]<threshold).mean(1) for x in piers])
            shared=bool(len(piers)>1 and (np.sum(pier_dark.mean(1)>.61)>=4 or sum(ledges)>=len(bays)*.70)
                        and (np.mean(abs(np.diff(lower,axis=1))>29,axis=1)>.18).sum()>=6
                        and (lower<threshold).mean(1).max()>.62)
        # A horizontal course usually has a common sill and lintel. Avoid
        # snapping to an unrelated shadow just because it is a stronger edge.
        # Shrink noisy measurements towards the row, retaining local offsets.
        med_sill=np.median([b['sill'] for b in bays])
        med_head=np.median([b['head'] for b in bays])
        med_width=np.median([b['w'] for b in bays])
        arched=[b['arch'] for b in bays if b['arch']>.12]
        for bi,bay in enumerate(bays):
            sill=bay['sill']
            if shared or bay['depth']>0:
                bay['sill']=bottom+.19
            else:
                bay['sill']=float(med_sill+np.clip((sill-med_sill)*.44,-.085,.085))
            bay['head']=float(med_head+np.clip((bay['head']-med_head)*.48,-.09,.09))
            bay['head']=min(top-(.43 if h==roof else .14),max(bay['sill']+.8,bay['head']))
            if len(arched)*2>len(bays):
                bay['arch']=float(np.median(arched))
            elif bay['arch']<.25 or shared:
                bay['arch']=0.
            if top-bay['head']<.56:bay['pediment']=False
            if top-bay['head']<.30:bay['ledge']=0.
            if shared:bay['rail']=.89
            if .7*med_width<bay['w']<1.45*med_width:
                bay['w']=float(.56*bay['w']+.44*med_width)
        rows.append(dict(bottom=bottom,top=top,belt=belt,bays=bays,balLeft=.012,balRight=.988,
                         depth=.91 if shared else 0.))
    # Stabilize jamb axes against all other levels without imposing
    # equal spacing. Keep half of each shared pier free on both sides.
    if len(set(len(r['bays']) for r in rows))==1:
        axes=np.median([[b['x'] for b in row['bays']] for row in rows],axis=0)
        for row in rows:
            for i,bay in enumerate(row['bays']):
                bay['x']=float(axes[i]+np.clip(.44*(bay['x']-axes[i]),-.12/s['width'],.12/s['width']))
    for row in rows:
        a=row['bays']
        for i,bay in enumerate(a):
            prev=a[i-1]['x'] if i else -bay['x']
            nxt=a[i+1]['x'] if i+1<len(a) else 2-bay['x']
            bay['w']=min(bay['w'],min(nxt-bay['x'],bay['x']-prev)-.21/s['width'])
            assert bay['w']*s['width']>.4
    # Fit storefront jambs only above common car height, retaining the sign
    # and entrance identities. Enforce clear piers and no crossing.
    gf=dx[round(P*2.1):max(round(P*2.5),bounds[0]-12)].mean(0)
    gf=norm(smooth(gf,1.2))
    openings=wall['openings']
    left=[];right=[]
    for i,op in enumerate(openings):
        a,b=op['left']*W,op['right']*W
        prior=0 if not i else (a+openings[i-1]['right']*W)/2+1
        after=W if i==len(openings)-1 else (b+openings[i+1]['left']*W)/2-1
        delta=min(.61*P,(b-a)*.208)
        left.append(float(max(prior,maxnear(gf,a,delta,delta*.77))/W))
        right.append(float(min(after,maxnear(gf,b,delta,delta*.77))/W))
    # Skyline runs above the cornice. Exclude skinny chimneys, and treat
    # a continuous line of narrow vertical bars as a roof terrace.
    trace=smooth(d['skyline'].astype('f'),2)
    rise=trace-np.percentile(trace,27)
    runs=np.flatnonzero(np.diff(np.r_[0,(rise>.58*P).astype(int),0])).reshape(-1,2)
    dormers=[]
    for a,b in runs:
        if not .84*P<b-a<3.2*P or a<5 or b>=W-5:continue
        ht=np.median(rise[a:b])/P
        if .71<ht<2.95:
            dormers.append(((a+b)/2/W,(b-a)*.68/W,float(np.clip(ht,.88,1.82))))
    terrace=bool(not dormers and (dx[roof:roof+30]>14).mean()>.071)
    crown=float(np.clip(.21+.016*np.max(d['profile'][roof-20:roof+2]),.24,.52))
    fit=dict(key=wall['key'],ground=ground,left=left,right=right,rows=rows,crown=crown,
             dormerX=[x[0] for x in dormers],dormerW=[x[1] for x in dormers],dormerH=[x[2] for x in dormers],terrace=terrace)
    return fit,dict(key=s['key'],slope=d['slope'],bounds=bounds,used_prior=bool(d['inferred']),openings=audit)

if __name__=='__main__':
    fits=[];audit=[]
    for s in read(H/'sites.json'):
        d=parse(s)
        fit,info=estimate(d)
        fits.append(fit);audit.append(info)
        o=info['openings']
        print(s['key'],len(fit['rows']),len(o),'shutters',sum(bool(q['shutters']) for q in o),'rail',sum(bool(q['rail']) for q in o),'bal',sum(bool(q['depth']) for q in o),'long',sum(bool(r['depth']) for r in fit['rows']),'dormers',len(fit['dormerX']),'prior',info['used_prior'])
    for fit,s in zip(fits,read(H/'sites.json'),strict=True):
        assert all(0<=a<b<=1 and (i==0 or a>=fit['right'][i-1]) for i,(a,b) in enumerate(zip(fit['left'],fit['right'])))
        previous=fit['ground']
        for r in fit['rows']:
            assert previous==r['bottom']<r['top']
            previous=r['top']
            x=0
            for b in r['bays']:
                assert b['x']-.5*b['w']>x and b['x']+.5*b['w']<1
                assert r['bottom']<b['sill']<b['head']-b['arch']<=b['head']<r['top']
                x=b['x']+.5*b['w']
        assert previous==s['wall']['eave']
    save(G/'fits.json',fits);save(G/'measurements.json',audit)
