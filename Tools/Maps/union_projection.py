"""Orthographic material capture from the unmodified half of the local game pair.
MODEL=... python3 Tools/Maps/union_projection.py
Run before Blender finish. Reading raw positions keeps reruns independent of edits.
"""
from pathlib import Path
import os,struct
import numpy as np
from scipy.ndimage import gaussian_filter, distance_transform_edt
from union_survey import project
from union_detail import local

PPM=20
WIDTH,HEIGHT=220,62

def capture(root):
    buffers={}
    for k in 'NSWE':
        dims=(HEIGHT*PPM,WIDTH*PPM)
        buffers[k]=(np.zeros(dims+(3,),np.uint8),np.full(dims,-1000.,np.float32))
    with (root/'square.usq').open('rb') as f:
        magic,count=struct.unpack('<4sI',f.read(8))
        assert magic==b'USQ1'
        for _ in range(count):
            w,h,nv,ni=struct.unpack('<4I',f.read(16))
            img=np.fromfile(f,'u1',w*h*3).reshape(h,w,3)
            a=np.fromfile(f,'<f4',nv*3).reshape(nv,3)
            f.seek(12*nv,1)
            uv=np.fromfile(f,'<f4',nv*2).reshape(nv,2)
            t=np.fromfile(f,'<i4',ni).reshape(-1,3)
            if np.ptp(a,axis=0).max()<.1:continue
            x,y,z=local(a[:,[0,2,1]]).T
            for s,u,d in [('N',x,y),('S',x,-y),('W',y,-x),('E',y,x)]:
                start=78 if s in 'WE' else 58
                if d.max()<start or d.min()>117 or z.min()>HEIGHT:continue
                select=t[(d[t].mean(1)>start)&(d[t].min(1)<117)]
                pos=np.column_stack(((u+WIDTH/2)*PPM,z*PPM,-d))
                project(pos,uv,select,img,*buffers[s])
    result={}
    for side,(photo,depth) in buffers.items():
        # Fill seams but reject imagery from other blocks.
        occluded=depth < (-114 if side in 'WE' else -73)
        idx=distance_transform_edt(occluded,return_distances=False,return_indices=True)
        photo[occluded]=photo[tuple(idx[:,occluded])]
        col=photo.astype('f')
        # Resample the scan texels without ringing at high-contrast jambs.
        smooth=gaussian_filter(col,(.84,.84,0))
        detail=smooth-gaussian_filter(smooth,(3.2,3.2,0))
        result[side]=np.clip(smooth+np.clip(detail*.32,-11,11),0,255).astype('u1')
    np.savez_compressed(root/'elevations.npz',ppm=PPM,**result)

if __name__=='__main__':capture(Path(os.environ['MODEL']))
