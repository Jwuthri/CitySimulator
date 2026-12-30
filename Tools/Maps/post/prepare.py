"""Calibrate local Post St survey inputs for union_blender.py finish.

Run with MODEL set to the local study directory and five local page asset
manifests as arguments. No requests or consumer credentials are needed.
"""
import json,sys,os
from urllib.parse import parse_qs,urlparse
import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates
from pathlib import Path

def panorama(ids,scale=1):
    layer=np.zeros((4096*scale,8192*scale,3),'u1')
    for idx in ids:
        for a in json.load(open(sys.argv[idx+1]))['assets']:
            q=parse_qs(urlparse(a['url']).query)
            x,y=[int(q[k][0])*512 for k in ('x','y')]
            with Image.open(a["path"]) as tile:
                if tile.size!=(512,512):continue
                layer[y:y+512,x:x+512]=np.asarray(tile.convert('RGB'))
    return layer

def camera(img,u0,f,cx,cy):
    scale=len(img)//4096
    def project(u,v):
        x=(u-cx)/f
        h=(cy-v)/f
        s=8192/(2*np.pi)
        i=(u0+s*np.arctan(x))%8192
        j=2048-s*np.arctan2(h,np.hypot(1,x))
        return np.stack([map_coordinates(img[:,:,c],(j*scale-.5,i*scale-.5),order=1,mode='grid-wrap') for c in range(3)],axis=-1)
    return project


def wall(cam,w,h,corners):
    # Intersect normalized elevation coordinates with the perspective plane.
    A=[]
    for (u,v),(x,y) in zip(((0,0),(1,0),(0,1),(1,1)),corners):
        A.extend([[u,v,1,0,0,0,-x*u,-x*v],[0,0,0,u,v,1,-y*u,-y*v]])
    mat=np.append(np.linalg.solve(A,np.ravel(corners)),1).reshape(3,3)
    strips=[]
    for y in range(0,h,128):
        v,u=np.mgrid[y:min(y+128,h),:w]
        x,y,d=mat@np.array([(u.ravel()+.5)/w,(v.ravel()+.5)/h,np.ones(u.size)])
        strips.append(cam((x/d).reshape(u.shape),(y/d).reshape(u.shape)))
    return np.concatenate(strips)

# Local camera coordinates in each gnomonic projection, top left first.
# 355 Post (street and high angle), Saks, east of 340 Post, 355 Post detail.
front=camera(panorama([0,1]),1840,420,650,1610)
west=camera(panorama([2]),1860,220,660,775)
east=camera(panorama([3]),1510,450,720,805)
ground=camera(panorama([4],2),1840,840,630,430)
textures=dict(
 tiffany=wall(ground,1280,448,[(1,104),(1283,32),(13,553),(1302,542)]),
 upper=wall(front,1024,1536,[(310,533),(913,468),(335,1446),(975,1411)]),
 saks=wall(west,1600,1040,[(222,247),(1125,-42),(270,816),(1135,810)]),
 arches=wall(front,576,816,[(967,1165),(1292,1139),(994,1664),(1341,1660)]),
 garage=wall(east,352,856,[(685,408),(854,333),(705,854),(883,865)]),
)

for key,t in textures.items():
    if (t.max(axis=2)==0).mean()>.03:
        raise ValueError(f"Missing source coverage for {key}")
dest=Path(os.environ['MODEL'])/'post-street.npz'
np.savez(dest,**textures)

