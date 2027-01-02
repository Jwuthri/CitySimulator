"""Offline geometric registration. Anchor the saved primary. Fit only secondary poses."""
from hybrid_sources import image,load,project,cal,cameras
from hybrid_replay import H,J,T,read,save
from hybrid_materials import gray,blur
from scipy.optimize import least_squares
from scipy.spatial.transform import Rotation
import cv2,numpy as np
from pathlib import Path

N=1024
sift=cv2.SIFT_create(nfeatures=5300,contrastThreshold=.028)
axis=(np.arange(N)+.5)/N
u,v=np.meshgrid(axis,1-axis)
def eye(i):
    return np.r_[cameras[i]['source']['gps'],2.5]

def fit(ref,first,other,xyz,s,i):
    a,x=first
    b,y=sift.detectAndCompute(gray(other),None)
    matcher=cv2.BFMatcher()
    back=matcher.match(x,y)
    pairs=[(a[m.trainIdx].pt,b[m.queryIdx].pt) for m,n in matcher.knnMatch(y,x,k=2)
           if m.distance<.80*n.distance and back[m.trainIdx].trainIdx==m.queryIdx]
    info=dict(id=i,matches=len(pairs),accepted=False)
    if len(pairs)<12:return info,None
    dst,src=np.float32(pairs).transpose(1,0,2).copy()
    # Seed a physically constrained solve from consensus correspondences.
    seed,inliers=cv2.estimateAffine2D(src,dst,ransacReprojThreshold=6,maxIters=6500)
    if seed is None:return info,None
    ok=inliers.ravel()>0
    info['inliers']=int(ok.sum())
    if ok.sum()<12 or np.ptp(dst[ok],axis=0).min()<N*.12:return info,None
    origin=np.r_[s['left'],0.]
    tangent=np.r_[np.subtract(s['right'],s['left'])/s['width'],0]
    normal=np.array([-tangent[1],tangent[0],0])
    base=eye(i)
    height=s['wall']['eave']
    def world(points):
        return origin+tangent*(points[:,0:1]+.5)*s['width']/N+np.array([0,0,height])*(1-(points[:,1:2]+.5)/N)
    direction=world(src[ok])-base
    def error(p):
        e=base+p[:3]
        rays=Rotation.from_rotvec(p[3:]).apply(direction)
        q=e-origin+rays*((origin-e)@normal/(rays@normal))[:,None]
        return np.column_stack((q@tangent/s['width'],1-q[:,2]/height))*N-.5-dst[ok]
    def residual(p):
        return np.r_[error(p).ravel(),p/np.array([.45,.45,.18,.009,.009,.009])]
    limits=np.array([4.5,4.5,.85,.072,.072,.072])
    p=least_squares(residual,np.zeros(6),bounds=(-limits,limits),loss='soft_l1',f_scale=3,max_nfev=60).x
    err=np.median(np.linalg.norm(error(p),axis=1))
    info.update(delta_xyz_m=p[:3],rotvec_deg=np.rad2deg(p[3:]),median_px=float(err))
    if err>5 or np.max(abs(p)/limits)>.995:return info,None
    rot=np.array(cal[cameras[i]['key']]['matrix'])@Rotation.from_rotvec(p[3:]).as_matrix().T
    aligned=project(load(i),rot,xyz-(base+p[:3]))
    # Check dense non-feature pixels, independent of sparse fitting.
    def quality(im):
        l=gray(im).astype('f')
        return np.clip(blur(l,2)-blur(l,11),-34,34)
    f=quality(ref)
    def corr(im):
        g=quality(im)
        crop=np.s_[45:780:3,36:-36:3]
        return float(np.corrcoef(f[crop].ravel(),g[crop].ravel())[0,1])
    before,after=corr(other),corr(aligned)
    info.update(before=before,after=after)
    info['accepted']=after>.34 and after>before+.05
    return info,aligned if info['accepted'] else None

def fuse(s):
    left,right=np.array(s['left']),np.array(s['right'])
    height=s['wall']['eave']
    xyz=np.dstack((left+(right-left)*u[:,:,None],v*height))
    sid=s['source']['id']
    ref=image(sid,xyz)
    features=sift.detectAndCompute(gray(ref),None)
    trials=[]
    images=[ref]
    offsets=[eye(sid)]
    for i in s['alternates']:
        assert i!=s['held']
        info,other=fit(ref,features,image(i,xyz),xyz,s,i)
        trials.append(info)
        if other is not None:
            images.append(other)
            offsets.append(eye(i)+info['delta_xyz_m'])
    walls=np.float32(images)
    med=np.median(walls,axis=0)
    weights=[]
    masks=[]
    for j,im in enumerate(walls):
        diff=blur(abs(im-med).mean(2),6)
        b,g,r=cv2.split(im)
        h=v*height
        veg=(g>r+17)&(g>b+16)&(g<205)
        sky=(b>r+30)&(b>g+9)&(h>height*.82)&(b>150)
        # Street foreground often crosses several modeled mullions. Reject
        # bright/red paint, foliage, and moving or parallax-inconsistent patches.
        obstacle=(h<2.68)&((gray(im)>162)|(im.max(2)-im.min(2)>68)|(diff>34))
        bad=cv2.dilate((veg|sky|obstacle).astype('uint8'),np.ones((13,13),'uint8'))
        masks.append(bad)
        along=(xyz[:,:,:2]-offsets[j][:2])@(right-left)/s['width']
        w=1/(1+(along/5.5)**2)
        weights.append((1-bad)*(1.4 if j==0 else 1.)*w*np.exp(-(diff/41)**2))
    weights=np.float32(weights)
    total=weights.sum(0)
    alpha=weights/np.maximum(total,1e-8)
    blend=(walls*alpha[:,:,:,None]).sum(0)
    missing=total<.003
    blend[missing]=ref[missing]
    # Preserve an explicit missing mask for replacement with modeled surfaces.
    mask=np.array(masks[0],bool)
    info=dict(key=s['key'],primary=sid,held=s['held'],trials=trials,
              secondary_weight=float(alpha[1:].sum(0).mean()),masked=float(mask.mean()),
              recovered=float((mask&~missing).mean()),missing=float(missing.mean()))
    return np.uint8(np.clip(blend,0,255)),missing,info

def sign_reference(s):
    # Higher sampling density in the band containing the lettering.
    l,r=np.array(s['left']),np.array(s['right'])
    a,b=np.meshgrid((np.arange(round(150*s['width'])+900)-450+.5)/(150*s['width']),5.2-(np.arange(420)+.5)/150)
    return image(s['source']['id'],np.dstack((l+(r-l)*a[:,:,None],b)))

if __name__=='__main__':
    cv2.setRNGSeed(0)
    results=[]
    for s in read(H/'sites.json'):
        k=s['key']
        photo,mask,info=fuse(s)
        results.append(info)
        assert cv2.imwrite(str(T/(k+'-photo.png')),photo)
        assert cv2.imwrite(str(T/(k+'-mask.png')),np.uint8(mask)*255)
        assert cv2.imwrite(str(T/(k+'-strip.png')),sign_reference(s))
        print(k,[(t['inliers'],round(t.get('after',0),2)) for t in info['trials'] if 'inliers' in t],flush=True)
    save(J/'alignment.json',results)
