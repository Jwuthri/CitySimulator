"""Bake close-up head materials from the project's original street GLBs.
Run from project root with NumPy, Numba, Pillow and SciPy installed.
"""
import io
import json
import struct
from pathlib import Path
import numpy as np
from numba import njit
from PIL import Image
from scipy.ndimage import distance_transform_edt

models=Path("Assets/Resources/StreetModels")
source=Path("Build/StreetModels/Source")
names={int(row.split('|')[1]):row.split('[')[1].split(']')[0]
       for row in Path('STREET-MODELS.md').read_text().splitlines()
       if row.startswith('| ') and row[2].isdigit()}

def albedo(i):
    with (source/(names[i]+'.glb')).open('rb') as f:
        d=json.loads(f.read(struct.unpack('<4sIII4s',f.read(20))[3]))
        f.read(8)
        v=d['bufferViews'][d['images'][0]['bufferView']]
        f.seek(v.get('byteOffset',0),1)
        return np.asarray(Image.open(io.BytesIO(f.read(v['byteLength']))).convert('RGB'))

@njit
def render(p,faces,tex):
    z=np.zeros((256,256),dtype=np.float32)-200
    dst=np.zeros((256,256,3),dtype=np.uint8)
    for a,b,c in faces:
        ax,ay=p[a,:2]
        bx,by=p[b,:2]
        cx,cy=p[c,:2]
        if min(ay,by,cy)>255:continue
        det=(bx-ax)*(cy-ay)-(by-ay)*(cx-ax)
        if abs(det)<1e-8:continue
        for j in range(max(0,int(min(ay,by,cy))),min(256,int(max(ay,by,cy))+1)):
            for k in range(max(0,int(min(ax,bx,cx))),min(256,int(max(ax,bx,cx))+1)):
                u=((k-ax)*(cy-ay)-(j-ay)*(cx-ax))/det
                v=((bx-ax)*(j-ay)-(by-ay)*(k-ax))/det
                w=1-u-v
                if min(w,u,v)<-1e-6:continue
                depth=w*p[a,2]+u*p[b,2]+v*p[c,2]
                if depth<=z[j,k]:continue
                z[j,k]=depth
                x=np.minimum(tex.shape[1]-1.001,max(0.,(w*p[a,6]+u*p[b,6]+v*p[c,6])*tex.shape[1]-.5))
                y=np.minimum(tex.shape[0]-1.001,max(0.,(1-w*p[a,7]-u*p[b,7]-v*p[c,7])*tex.shape[0]-.5))
                r,s=int(x),int(y)
                dx,dy=x-r,y-s
                for l in range(3):
                    dst[j,k,l]=round((1-dy)*((1-dx)*tex[s,r,l]+dx*tex[s,r+1,l])+dy*((1-dx)*tex[s+1,r,l]+dx*tex[s+1,r+1,l]))
    return z,dst

def bake(i):
    data=(models/f'{i:02}.citymesh').read_bytes()
    n,m=struct.unpack_from('<ii',data)
    p=np.frombuffer(data,'<f4',8*n,8).reshape(n,8).copy()
    faces=np.frombuffer(data,'<u2',m,8+32*n).reshape(-1,3)
    h=p[:,1].max()
    region=p[(p[:,1]>.86*h)&(p[:,1]<.936*h)&(abs(p[:,0])<.052)]
    nose=region[region[:,2].argmax(),:3].copy()
    p[:,:3]=(p[:,:3]-nose)*[-1000,-1000,1000]+[127.5,127.5,0]
    depth,rgb=render(p,faces,albedo(i))
    nearest=distance_transform_edt(depth<=-200,return_distances=False,return_indices=True)
    return rgb[tuple(nearest)],depth

# Eye centres in mm in the frontal reference frame. Preserve asymmetry and
# measure from the visible face even when a visor projects beyond the nose.
# Columns are left x, right x, eye y, lip y and half aperture width.
fits=[
 (93,161,95,162,14),(93,159,99,163,14),(95,155,94,154,13),(94,165,84,151,14),
 (93,162,99,164,14),(91,159,98,159,13),(101,154,102,153,12),(94,164,97,165,14),
 (95,161,89,160,14),(94,158,94,155,14),(100,162,96,157,14),(95,158,95,161,14),
 (95,161,94,163,14),(94,160,95,158,14),(98,152,101,153,13),(96,165,88,158,12),
 (92,161,95,163,14),(93,158,106,163,14),(98,163,95,158,14),(94,162,91,165,14),
 (91,163,88,155,14),(113,175,152,216,13),(83,166,183,246,16),(87,164,91,161,13),
 (97,162,89,156,14),(84,168,91,152,0),(91,162,94,155,14),(94,161,95,162,14),
 (94,161,97,165,14),(95,162,92,153,14),(88,171,99,162,17),(84,155,149,216,14),
 (97,161,94,160,14),(92,161,90,157,14),(94,158,92,153,13),(92,161,88,159,14),
 (95,159,91,157,13),(86,158,93,156,14),(87,167,95,155,15),(97,166,99,169,13),
 (101,157,98,159,13),(96,162,96,159,14),(93,164,98,155,13),(94,161,94,163,14),
 (96,161,95,166,14),(89,159,96,159,14),(79,168,211,275,16),(93,167,99,161,0),
 (94,157,94,162,14),(80,152,169,231,14),(96,165,94,165,14),(90,164,96,158,14),
 (89,164,93,159,14),(88,163,80,150,14),(89,161,92,157,14),(93,151,92,162,13)
]
if __name__=='__main__':
    cast=list(range(8,16))+list(range(37,85))
    values=[]
    assert len(cast)==len(fits)
    for j in range(0,len(cast),16):
        sheet=np.zeros((256*((len(cast[j:j+16])+3)//4),1024,3),np.uint8)
        for k,i in enumerate(cast[j:j+16]):
            rgb,depth=bake(i)
            left,right,eye,mouth,r=fits[j+k]
            # Store face data in the head material. The front projection
            # uses the same bind-space origin as ResidentRig.
            yy,xx=np.mgrid[:256,:256]
            skin=rgb.astype(np.float32)
            for x in [left,right]:
                if not r:continue
                # Reconstruct a continuous eyelid surface underneath the
                # animating iris, sclera, lashes and lid margin.
                dy=yy-eye
                dx=xx-x
                t=np.clip((dy+9)/20,0,1)[...,None]
                above=skin[eye-10:eye-7].mean(0)
                below=skin[eye+10:eye+13].mean(0)
                zone=np.clip(2.8-1.9*((dx/(r+2))**2+(dy/9)**2),0,1)[...,None]
                lid=((1-t)*above+t*below)*(.86+.1*t)
                skin=skin*(1-zone)+lid*zone
            Image.fromarray(skin.astype('uint8')).save(models/f'{i:02}Head.png')
            values.append(f'            {i} => new Vector4({127.5-left}f,{127.5-right}f,{127.5-eye}f,{r}f),')
            # Neutral orthographic material previews, one pixel per mm.
            sheet[k//4*256:k//4*256+256,k%4*256:k%4*256+256]=np.where((depth>-200)[:,:,None],rgb,118)
        Image.fromarray(sheet).save('Build/LivingStreets/Bind%d.png'%(j//16))
    Path('Assets/Scripts/ResidentEyes.cs').write_text('''// Generated from the local model fittings in Tools/portrait-bake.py.
using UnityEngine;
namespace Haven
{
    public static class ResidentEyes
    {
        public static Vector4 Fit(int model)=>model switch{
'''+'\n'.join(values)+'''
            _=>default
        };
    }
}
''')
