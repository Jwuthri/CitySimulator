"""Plane-sweep stereo for glazing and rail surfaces at fixed measured openings."""
import numpy as np
import cv2
from hybrid_stereo import P

def band(a):
    a=a.astype('f')
    return cv2.GaussianBlur(a,(0,0),1.35)-cv2.GaussianBlur(a,(0,0),6)

def plane_map(c1,c2,d):
    # Intersect a primary ray with the trial depth, then project from
    # the second eye back to that camera's rectification plane.
    ratio=c2[2]/(c2[2]-d)
    scale=ratio*(1-d/c1[2])
    offset=ratio*d*(c1[:2]/c1[2]-c2[:2]/c2[2])
    return scale,offset

def sweep(ref,other,c1,c2,b,W,rail=False):
    # Repeated measurements are relative to adjacent stone. This removes
    # common shifts from the assumed registration plane.
    w=b['w']*W
    x=b['x']*W
    start=b['sill']+(.02 if rail else .57)
    end=min(b['head']-b['arch']-.06,b['sill']+(.72 if rail else 3.3))
    if end-start<.38:return
    a,z=np.mgrid[start:end:1.5/P,-w*.5-.50:w*.5+.50:1.5/P]
    xx=P*(x+z)-.5;yy=P*a-.5
    pane=abs(z)<w*.5-.03
    pier=(abs(z)>w*.5+.08)&(xx>=0)&(xx<ref.shape[1]-1)
    if min(pane.sum(),pier.sum())<80:return
    def sample(im,x,y):
        return cv2.remap(im,x.astype('f'),y.astype('f'),cv2.INTER_LINEAR)
    r=sample(ref,xx,yy)
    steps=np.arange(-.36,.94 if rail else .361,.02)
    scale,offset=zip(*(plane_map(c1,c2,d) for d in steps))
    m=np.array(scale)[:,None]
    u=(xx.ravel()+.5)*m-.5+P*np.array(offset)[:,0,None]
    v=(yy.ravel()+.5)*m-.5+P*np.array(offset)[:,1,None]
    if u.shape[1]>=32767:return
    patches=sample(other,u,v)
    estimates=[]
    for mask in [pane,pier]:
        f=r[mask]
        q=patches[:,mask.ravel()]
        if f.std()<3.1:return
        # Normalized cross-correlation with a uniqueness test.
        f=f-f.mean();q-=q.mean(1,keepdims=True)
        scores=(q*f).mean(1)/(np.sqrt((q*q).mean(1)+1)*f.std())
        if mask is pier:scores[abs(steps)>.24]=-1
        i=scores.argmax()
        alt=scores[abs(steps-steps[i])>.088].max()
        if scores[i]<.34 or scores[i]-alt<.038 or i==0 or i==len(steps)-1:return
        estimates.append(steps[i])
    return estimates[0]-estimates[1]
