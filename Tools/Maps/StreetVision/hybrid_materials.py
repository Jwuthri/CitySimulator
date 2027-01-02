"""Produce paired masonry and glazing maps and a flat control, entirely offline."""
import cv2
import numpy as np
import json
from draw import save,C,digest
from hybrid_sources import H,cameras,image
N=768
axis=(np.arange(N)+.5)/N
u,v=np.meshgrid(axis,1-axis)
sift=cv2.SIFT_create(nfeatures=4200,contrastThreshold=.02)

def gray(a):
    return cv2.cvtColor(a,cv2.COLOR_BGR2GRAY)

def blur(a,sigma):
    return cv2.GaussianBlur(a,(0,0),sigma)

def register(first,other):
    """Fit a residual in wall coordinates, allowing GPS translation and range error."""
    a,x=first
    b,y=sift.detectAndCompute(gray(other),None)
    if x is None or y is None or min(len(a),len(b))<10:
        return {},None
    matcher=cv2.BFMatcher()
    back=matcher.match(x,y)
    pairs=[(a[m.trainIdx].pt,b[m.queryIdx].pt) for m,n in matcher.knnMatch(y,x,k=2)
           if m.distance<.81*n.distance and back[m.trainIdx].trainIdx==m.queryIdx]
    info=dict(matches=len(pairs))
    if len(pairs)<9:
        return info,None
    dest,src=np.float32(pairs).transpose(1,0,2).copy()
    matrix,inliers=cv2.estimateAffinePartial2D(src,dest,ransacReprojThreshold=4,maxIters=3000)
    if matrix is None:
        return info,None
    ok=inliers.ravel()>0
    error=np.linalg.norm(dest[ok]-cv2.transform(src[ok,None,:],matrix)[:,0,:],axis=1)
    info.update(matrix=matrix,inliers=int(ok.sum()),residual_px=float(np.median(error)))
    if (ok.sum()<9 or ok.mean()<.24 or np.ptp(dest[ok],axis=0).min()<N*.15
        or abs(matrix[0,1])>.09 or not .80<matrix[0,0]<1.22 or abs(matrix[:,2]).max()>N*.22):
        return info,None
    return info,matrix

def fuse(s):
    left,right=np.array(s['left']),np.array(s['right'])
    xyz=np.dstack((left+(right-left)*u[:,:,None],v*s['wall']['eave']))
    sid=s['source']['id']
    ref=image(sid,xyz)
    features=sift.detectAndCompute(gray(ref),None)
    def score(i):
        gps=np.array(cameras[i]['source']['gps'])
        along=((xyz[:,:,:2]-gps)@(right-left))/s['width']
        return (1/(1+(along/5)**2)).astype('f')
    images=[ref.astype('f')]
    weights=[score(sid)]
    trials=[]
    for i in s['alternates']:
        assert i!=s['held']
        other=image(i,xyz)
        info,m=register(features,other)
        trials.append(dict(id=i,accepted=m is not None,**info))
        if m is None:
            continue
        aligned=cv2.warpAffine(other,m,(N,N))
        quality=cv2.warpAffine(score(i),m,(N,N))
        diff=blur(cv2.absdiff(gray(aligned),gray(ref)).astype('f'),3)
        # Reduce the influence of inconsistent lower plates, shadows and parallax.
        quality*=np.exp(-(diff/34)**2)*.84
        images.append(aligned.astype('f'))
        weights.append(quality)
    alpha=np.array(weights)
    alpha/=alpha.sum(axis=0)
    blend=(np.stack(images)*alpha[:,:,:,None]).sum(axis=0)
    return blend,dict(key=s['key'],primary=sid,held=s['held'],trials=trials,
                      secondary_weight=float(1-alpha[0].mean()))

def materials(s,photo,grid=None):
    N=photo.shape[0]
    if grid is None:
        axis=(np.arange(N)+.5)/N
        grid=np.meshgrid(axis,1-axis)
    u,v=grid
    wall=s['wall']
    y=v*wall['eave']
    ground=wall['ground']
    # Cameras in this survey are anonymised by the source. Further soften
    # street-height details on the control and exclude them from hybrid glass.
    street=np.clip((2.55-y)/.55,0,1).astype('f')[:,:,None]
    clean=photo*(1-street)+blur(photo,4.2)*street
    light=gray(clean)
    b,g,r=cv2.split(clean)
    foliage=(g>r+7)&(g>b+7)
    sky=(b>r+16)&(b>g+4)&(y>wall['eave']*.65)
    # Estimate a wall-specific albedo. Keep worn edges and low-frequency
    # colour, compress severe shadow and clip highlights.
    upper=(y>ground)&~sky&~foliage
    base=np.percentile(light[upper],69)
    chroma=clean.max(2)-clean.min(2)
    stone=upper&(light>max(85,base-70))&(chroma<59)
    tint=np.array(wall['tint'][::-1],np.float32)
    if stone.any():
        sample=np.median(clean[stone],axis=0)
        tint=.38*tint+.62*sample*np.clip(223/max(sample.mean(),1),.95,1.32)
    # Fill potentially duplicated windows using colour from bare stone
    # within each course. Geometry supplies the frame, shutter and reveal.
    mask=stone.copy()
    glazing=clean.copy()
    for level,row in enumerate(wall['rows']):
        lo,hi=row['bottom'],row['top']
        pitch=hi-lo
        for x,w in zip(row['x'],row['w']):
            half=w/(2*s['width'])
            mask[(y>lo+.13*pitch)&(y<hi-.36)&(abs(u-x)<1.03*half)]=False
            # Find a dark vertical bay near the decoded window centre, then
            # resample its interior into the game aperture without a second frame.
            top=int(N*(1-(hi-.54)/wall['eave']))
            bottom=int(N*(1-(lo+.18*pitch)/wall['eave']))
            span=max(2,int(half*N))
            center=round(x*N)
            cols=np.arange(max(span,center-span),min(N-span,center+span+1))
            if len(cols)==0 or bottom<=top:
                continue
            profile=cv2.blur(light[top:bottom].mean(0,keepdims=True),(span,1))[0]
            pick=cols[np.argmin(profile[cols]+22*abs(cols-center)/span)]
            a,bx=max(0,center-span-2),min(N,center+span+2)
            t,d=max(0,top-9),min(N,bottom+15)
            crop=clean[top:bottom,pick-int(span*.68):pick+int(span*.68)]
            detail=cv2.resize(crop,(bx-a,d-t),interpolation=cv2.INTER_LINEAR)
            glazing[t:d,a:bx]=detail
    # Reject high-contrast transitions that belong to an additional bay,
    # especially shutter slats outside the nominal opening. Restore fine
    # grain using bare wall samples without copying their silhouette.
    gradients=cv2.morphologyEx(light,cv2.MORPH_GRADIENT,np.ones((7,7),np.uint8))
    mask&=(gradients<34)&(light>base-52)
    valid=mask.astype('f')
    # Normalized convolution prevents dark shopfronts and sky from bleeding in.
    residual=np.clip(clean-base,-64,44)*valid[:,:,None]
    def fill(radius):
        return blur(residual,radius)/(blur(valid,radius)[:,:,None]+.025)
    broad=fill(19)
    local=fill(2)
    high=np.clip(clean-blur(clean,2),-35,35)*valid[:,:,None]
    stone_map=tint+.22*local+.18*broad+1.3*high
    rng=np.random.default_rng(s['seed'] & 0xffffffff)
    grain=gray(high)[mask]
    if len(grain)>200:
        grain=rng.choice(grain-grain.mean(),(N,N))
        stone_map+=np.clip(1.5*grain,-11,11)[:,:,None]
    # Continue horizontal masonry down past the fascia across bare piers.
    courses=np.abs(((y/.415+.5)%1)-.5)
    joints=np.exp(-(courses/.039)**2)
    stone_map-=joints[:,:,None]*np.where(y<ground,31,12)[:,:,None]
    # Retain actual course lines when they extend over a substantial span.
    lines=np.percentile(light,72,axis=1).astype('f')[:,None]
    course=np.clip(lines-blur(lines,4),-35,18)
    stone_map+=course[:,:,None]*.69*(y>ground)[:,:,None]
    stone_map-=np.exp(-y[:,:,None]/.88).astype('f')*39
    # Treat very light road-level foreground as an occluder. Fill with
    # subdued glass from above the pavement, never a silhouette or number plate.
    lower=(y<2.65)
    fallback=blur(cv2.remap(clean,(u*N).astype('f'),((.36+.32*v)*N).astype('f'),cv2.INTER_LINEAR),6)
    bad=(lower&((light>162)|(chroma>78)))|foliage|sky
    uncertain=blur(bad.astype('f'),5)[:,:,None]
    glazing=glazing*(1-uncertain)+fallback*.55*uncertain
    glazing=glazing*(1-street*.7)+blur(glazing,9)*street*.7
    glass=(.73*glazing+np.array([25,17,11],'f'))
    glass+=.28*(glazing-blur(glazing,3))
    # Avoid bright opaque panes on sunlit white plaster and clipped reflections.
    glass*=np.minimum(1,184/np.maximum(gray(glass),1))[:,:,None]
    # The display reflects the opposite upper storeys. Trace from each
    # facade into the same camera's backward hemisphere, excluding the road.
    eye=np.r_[s['source']['gps'],2.5]
    left,right=np.array(s['left']),np.array(s['right'])
    mid=(left+right)*.5
    across=eye[:2]-mid
    tangent=(right-left)/s['width']
    across-=tangent*np.dot(tangent,across)
    rays=np.dstack((eye[:2]+across*2.15+(0.5-u[:,:,None])*(right-left)*1.15,
                    5.1+y*2.15+.07*np.sin(38*u)))
    reflection=blur(image(s['source']['id'],rays).astype('f'),1.25)
    # Street-level obstructions cast no distinct shape in the inset glass.
    # Combine a broad measured tint with a sharper, dimmer reflection.
    diffuse=blur(glass,16)
    shop=(.27*diffuse+.35*reflection+np.array([10,8,4],'f'))
    shop*=np.clip(.72+.38*y/ground,.72,1.1)[:,:,None]
    glass=np.where((y<ground)[:,:,None],shop,glass)
    return clean,stone_map,glass

def write(mode,index,pixels):
    folder=C/'Hybrid'/mode
    folder.mkdir(parents=True,exist_ok=True)
    path=folder/f'surface-{index}.png'
    data=cv2.resize(pixels,(512,512),interpolation=cv2.INTER_AREA)
    if not cv2.imwrite(str(path),np.clip(data,0,255).astype('uint8')):
        raise IOError(path)
    return digest(path)

if __name__=='__main__':
    cv2.setRNGSeed(0)
    reports=[]
    for i,s in enumerate(json.loads((H/'sites.json').read_text())):
        photo,info=fuse(s)
        flat,wall,pane=materials(s,photo)
        info['maps']=[write('projection',i,flat),write('hybrid',2*i,wall),write('hybrid',2*i+1,pane)]
        reports.append(info)
        print(s['key'],[(t.get('inliers',0),t['accepted']) for t in info['trials']],round(info['secondary_weight'],3),flush=True)
    save(H/'registration.json',reports)
