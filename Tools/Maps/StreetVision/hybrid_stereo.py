"""Local-only, per-frontage stereo. Coordinates are metres along, up, out."""
from hybrid_replay import C,H,read,save,digest
from hybrid_sources import cameras,image,hashes,load,cal,project
from scipy.spatial.transform import Rotation
from scipy.optimize import least_squares
import numpy as np
import cv2

M=H/'Stereo'
CACHE=C/'Hybrid/stereo'
M.mkdir(exist_ok=True)
CACHE.mkdir(exist_ok=True)
cv2.setNumThreads(2)
P=54
sift=cv2.SIFT_create(nfeatures=5400,contrastThreshold=.019)
def basis(s):
    a=np.r_[s['left'],0.]
    t=np.r_[np.subtract(s['right'],s['left'])/s['width'],0.]
    return a,np.array([t,[0,0,1],[t[1],-t[0],0]])

def camera(s,i):
    a,r=basis(s)
    return r@(np.r_[cameras[i]['source']['gps'],2.5]-a)

def grid(s):
    y,x=np.mgrid[:round(P*(s['wall']['eave']+2)),:round(P*s['width'])]
    return np.dstack(((x+.5)/P,(y+.5)/P,x*0.))

def plane(eye,ray):
    return (eye-ray*(eye[2]/ray[:,2])[:,None])[:,:2]

def register(s,i,ref,kp,xyz):
    a,r=basis(s)
    cam=camera(s,i)
    raw=cv2.cvtColor(image(i,xyz),cv2.COLOR_BGR2GRAY)
    first,x=kp
    second,y=sift.detectAndCompute(raw,None)
    bf=cv2.BFMatcher()
    back=bf.match(y,x)
    pairs=[(first[m.queryIdx].pt,second[m.trainIdx].pt) for m,n in bf.knnMatch(x,y,k=2)
           if m.distance<.83*n.distance and back[m.trainIdx].trainIdx==m.queryIdx]
    trial=dict(id=i,pairs=len(pairs),accepted=False)
    if len(pairs)<9 or cam[2]<1:return trial,None
    u,v=np.float32(pairs).transpose(1,0,2).copy()
    # Repeated Paris windows can yield degenerate RANSAC clusters in which
    # a whole facade collapses to one bay. Bootstrap only plausible transforms.
    rng=np.random.default_rng(53)
    p0,p1=rng.integers(len(u),size=(2,16000))
    def complex_xy(x):return x[:,0]+1j*x[:,1]
    f,g=complex_xy(u),complex_xy(v)
    with np.errstate(invalid='ignore',divide='ignore'):
        scale=(f[p0]-f[p1])/(g[p0]-g[p1])
        shift=f[p0]-scale*g[p0]
    m=(abs(g[p0]-g[p1])>2*P)&(abs(scale-1)<.53)&(abs(scale.imag)<.12)
    m&=(abs(shift.real)<6*P)&(abs(shift.imag)<2.7*P)
    if not m.any():return trial,None
    errors=abs(scale[m,None]*g+shift[m,None]-f)
    idx=errors[np.argmax((errors<7.).sum(1))]<7.
    ok=idx.ravel()>0
    trial.update(inliers=ok.sum())
    if ok.sum()<8 or np.ptp(u[ok],axis=0).min()<P*1.9:return trial,None
    target=(u[ok]+.5)/P
    rays=np.column_stack(((v[ok]+.5)/P,np.zeros(ok.sum())))-cam
    def residual(p):
        return (plane(cam+p[:3],Rotation.from_rotvec(p[3:]).apply(rays))-target)*P
    limit=np.array([4.5,.85,3.8,.076,.076,.076])
    def loss(p):
        return np.r_[residual(p).ravel(),p/[.65,.2,.58,.012,.012,.012]]
    p=least_squares(loss,np.zeros(6),bounds=(-limit,limit),loss='soft_l1',f_scale=2.5).x
    err=np.median(np.linalg.norm(residual(p),axis=1))
    trial.update(median_px=err,correction=p,eye=cam+p[:3])
    if err>4 or max(abs(p)/limit)>.995:return trial,None
    rot=np.array(cal[cameras[i]['key']]['matrix'])@r.T@Rotation.from_rotvec(p[3:]).as_matrix().T@r
    aligned=cv2.cvtColor(project(load(i),rot,xyz-(a+(cam+p[:3])@r)),cv2.COLOR_BGR2GRAY)
    q=correlation(ref,aligned)
    valid=q[round(P*3.5):-2*P]
    trial.update(coverage=np.mean(valid>.29),median_corr=np.median(valid))
    trial['accepted']=bool(trial['coverage']>.14 and trial['median_corr']>.035)
    return trial,aligned

def correlation(a,b):
    def box(x):return cv2.boxFilter(x,-1,(67,63))
    def edges(x):
        x=x.astype('f')
        return cv2.GaussianBlur(x,(0,0),1.6)-cv2.GaussianBlur(x,(0,0),8.)
    a,b=edges(a),edges(b)
    return box(a*b)/np.sqrt((box(a*a)+3)*(box(b*b)+3))

def triangulate(c1,c2,x,y):
    # Closest approach of normalized back-projection rays. Reject the
    # near-parallel case in the caller. Return midpoint and ray separation.
    def ray(c,q):
        z=np.column_stack((q,np.zeros(len(q))))-c
        return z/np.linalg.norm(z,axis=1)[:,None]
    u,v=ray(c1,x),ray(c2,y)
    b=np.sum(u*v,axis=1)
    d=u@(c2-c1);e=v@(c2-c1)
    den=np.maximum(1e-10,1-b*b)
    t=(d-b*e)/den;f=(b*d-e)/den
    a=c1+t[:,None]*u;z=c2+f[:,None]*v
    return (a+z)*.5,np.linalg.norm(a-z,axis=1),(den>.019)&(t>0)&(f>0)

def recover(a,b,c1,c2):
    # Local corner tracking in registered images, with a forward/back test.
    # Include larger displacements for rails projecting in front of the wall.
    xy=cv2.goodFeaturesToTrack(a,12000,.002,5,blockSize=5)
    def track(a,b,xy):
        return cv2.calcOpticalFlowPyrLK(a,b,xy,None,winSize=(21,21),maxLevel=3,
            criteria=(cv2.TERM_CRITERIA_COUNT|cv2.TERM_CRITERIA_EPS,28,.025))
    uv,ok,err=track(a,b,xy)
    back,ok2,_=track(b,a,uv)
    keep=(ok&ok2).ravel().astype(bool)&(np.linalg.norm((xy-back)[:,0],axis=1)<1.25)&(err.ravel()<21)
    u,v=[(p[keep,0].astype(float)+.5)/P for p in (xy,uv)]
    xyz,sep,good=triangulate(c1,c2,u,v)
    good&=(sep<.045)&(xyz[:,2]>-.45)&(xyz[:,2]<1.35)&(xyz[:,1]>2.6)
    return np.column_stack((xyz,sep))[good]

def prepare():
    cv2.setRNGSeed(0)
    records=[]
    for s in read(H/'sites.json'):
        k=s['key'];sid=s['source']['id']
        assert s['held'] not in [sid]+s['alternates']
        a,r=basis(s)
        xyz=a+grid(s)@r
        cam=camera(s,sid)
        assert cam[2]>0
        ref=cv2.cvtColor(image(sid,xyz),cv2.COLOR_BGR2GRAY)
        kp=sift.detectAndCompute(ref,None)
        data=dict(primary=ref)
        trials=[]
        for i in s['alternates']:
            t,b=register(s,i,ref,kp,xyz)
            trials.append(t)
            if t['accepted']:
                cloud=recover(ref,b,cam,t['eye'])
                t['points']=len(cloud)
                data[i]=b
                data['cloud'+i]=cloud
        path=CACHE/(k+'.npz')
        np.savez_compressed(path,**data)
        records.append(dict(key=k,primary=sid,eye=cam,held=s['held'],trials=trials,
                         source_hashes={i:hashes[i] for i in [sid]+s['alternates']},cache_sha=digest(path)))
        print(k,[(t.get('inliers'),round(t.get('coverage',0),2),t.get('points',0)) for t in trials],flush=True)
    save(M/'pairs.json',records)

if __name__=='__main__':prepare()
