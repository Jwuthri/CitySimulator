"""Diagnostic only. Compare upper-wall contours on the excluded cameras.

This is an image-space agreement test. It is sensitive to lighting and occlusion
and is not a measurement of depth error. It never writes model inputs.
"""
import cv2
import numpy as np
from hybrid_replay import H,read,save,digest
from project import basis,pinhole

G=H/'Geometry'
cv2.setNumThreads(2)

def upper_wall(s,p):
    # Intersect every reference camera ray with the mapped frontage. Ignore
    # the entire shop floor, roofs, opposite buildings and surrounding street.
    rays=pinhole(720,480,p['fov'])@basis(np.subtract(p['aim'],p['eye']))
    a=np.array(s['left'])
    tangent=(np.array(s['right'])-a)/s['width']
    normal=np.array([-tangent[1],tangent[0]])
    c=np.array(p['eye'])
    with np.errstate(divide='ignore'):
        depth=((a-c[:2])@normal)/(rays[:,:,:2]@normal)
    x=(c[:2]-a)@tangent+depth*(rays[:,:,:2]@tangent)
    height=c[2]+rays[:,:,2]*depth
    return (depth>0)&(x>.18)&(x<s['width']-.18)&(height>s['wall']['ground']+.65)&(height<s['wall']['eave']-.22)

def edges(path,region):
    l=cv2.imread(str(path),cv2.IMREAD_GRAYSCALE)
    assert l.shape==(960,1440)
    l=cv2.resize(l,(720,480),interpolation=cv2.INTER_AREA)
    l=cv2.createCLAHE(2.,(12,8)).apply(l)
    edge=cv2.Canny(cv2.GaussianBlur(l,(5,5),.9),40,90)>0
    return edge&region

def score(a,b,tol):
    kernel=cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*tol+1,2*tol+1))
    def hit(x,y):
        near=cv2.dilate(y.astype('uint8'),kernel)
        return float(near[x].mean()) if x.any() else 0.
    p=hit(b,a);r=hit(a,b)
    return 2*p*r/max(1e-8,p+r)

def compare(G=G):
    sites={s['key']:s for s in read(H/'sites.json')}
    result={}
    modes=['refined','fitted']
    for tol in [2,4]:
        rows=[]
        for p in read(H/'references.json'):
            if not p['key'].endswith('-held'):continue
            s=sites[p['site']]
            assert s['held']==p['panorama'] and s['held'] not in s['alternates']
            region=upper_wall(s,p)
            path=H/p['photo']
            assert digest(path)==p['sha']
            reference=edges(path,region)
            row=dict(key=p['key'],pixels=int(region.sum()))
            for m in modes:
                shot=G/m/('game-'+p['key']+'.png')
                row[m]=score(reference,edges(shot,region),tol)
            rows.append(row)
        assert len(rows)==16
        avg={m:float(np.mean([r[m] for r in rows])) for m in modes}
        result[str(tol)]=dict(mean=avg,improved=sum(r['fitted']>r['refined'] for r in rows),views=rows)
        print(tol,avg,result[str(tol)]['improved'])
    save(G/'edge-check.json',result)

if __name__=='__main__':compare()
