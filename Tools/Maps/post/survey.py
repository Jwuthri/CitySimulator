"""Local survey projection for the Union Square study. No network access."""
import json
from urllib.parse import parse_qs,urlparse
import numpy as np
from pathlib import Path

def panorama(manifest_path,scale=1):
    from PIL import Image
    ids=[manifest_path] if isinstance(manifest_path,(str,Path)) else manifest_path
    layer=np.zeros((4096*scale,8192*scale,3),'u1')
    for path in ids:
        for a in json.load(open(path))['assets']:
            q=parse_qs(urlparse(a['url']).query)
            if int(q['zoom'][0]) != 4+(scale==2):continue
            x,y=[int(q[k][0])*512 for k in ('x','y')]
            with Image.open(a["path"]) as tile:
                if tile.size!=(512,512):continue
                layer[y:y+512,x:x+512]=np.asarray(tile.convert('RGB'))
    return layer

def camera(img,u0,f,cx,cy):
    from scipy.ndimage import map_coordinates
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


from post.facades import Wall
from union_materials import xyz, textured


class Front(Wall):
    """A wall in screen order. Local positive depth points into the building."""

    def __init__(self,g,pixels,side,lo,hi,plane,z0,z1,size=None):
        assert hi>lo and z1>z0 and plane>0
        self.side=side
        self.plane=plane
        # Geary and Stockton face away from the game sun. Lift the midtones
        # slightly because the projected street photos already contain shade.
        if side in 'SE':
            curve=np.linspace(0,1,256,dtype='f')[:,None]**[.84,.89,.98]
            pixels=np.rint(255*curve).astype('u1')[pixels,np.arange(3)]
        self.pixels=pixels
        self.points,self.faces,self.coords=[],[],[]
        self.w,self.h=size or pixels.shape[1::-1]
        self.x0,x1=(lo,hi) if side in 'NW' else (hi,lo)
        self.z1=z1
        self.dx=(x1-self.x0)/self.w
        self.dz=(z1-z0)/self.h
        # Carry the Powell backing below the lowest point on the sloping walk.
        if side=='W' and z0<1: z0=-1.0
        center=xyz(side,(hi+lo)/2,plane+2.1,(z0+z1)/2)
        w,d=(hi-lo,2.30) if side in 'NS' else (2.30,hi-lo)
        g.box(*center,w,d,z1-z0,0x928b81)
        # Bridge the roof cut and the curb grade without covering the masonry.
        if side!='N':
            span=hi-lo
            w,d=(span,3.72) if side=='S' else (3.72,span)
            g.box(*xyz(side,(hi+lo)/2,plane+1.86,z1-.062),w,d,.12,0xada597)
            if z0<1:
                g.box(*xyz(side,(hi+lo)/2,plane+1.86,z0-1),w,d,2.,0x746f68)

    def quad(self,points,uv):
        if self.side=='W':
            # Taper the storefronts to Powell’s grade, keeping upper sills level.
            points=[(u,d,z+max(0,min(1,(6.5-z)/6.1))*(.018*u-.44))
                    for u,d,z in points]
        super().quad([xyz(self.side,u,self.plane+(d-62.10),z) for u,d,z in points],uv)

    def finish(self,name):
        assert self.points
        return textured(name,self.points,self.faces,self.coords,self.pixels[::-1])


def load_fronts(root, name):
    """Resolve optional local inputs independently. Keep original fallback models."""
    from importlib import import_module
    groups={'Post Street':('post','apple'),'Stockton Street':('stockton',),
            'Powell and Geary':('powell','geary')}
    fronts={}
    for street in groups[name]:
        path=root/(street+'-street.npz')
        if path.is_file():
            module='facades' if street=='post' else street
            fronts[street]=(import_module('post.'+module),path)
    return fronts
