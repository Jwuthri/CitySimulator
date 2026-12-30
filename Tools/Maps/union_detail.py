"""Local street coordinates, fitted surfaces and packed display colors for Union Square."""
import math
import numpy as np
from union_trees import add, mul, cross, norm, sub, dot

ROT=np.array([[.98714,-.15988,0],[.15988,.98714,0],[0,0,1.]])
ORIGIN=np.array([-1.65,.83,0])
def local(p): return (p-ORIGIN) @ ROT
def world(p): return p @ ROT.T + ORIGIN

def rgb(c):
    return (c>>16,(c>>8)&255,c&255) if isinstance(c,int) else tuple(c)

def shade(c,f):
    return tuple(min(255,round(v*f)) for v in rgb(c))

class Geometry:
    def __init__(self):
        self.points=[]
        self.faces=[]
        self.colors=[]

    def tri(self,a,b,c,color):
        i=len(self.points)
        self.points.extend((a,b,c))
        self.faces.append((i,i+1,i+2))
        self.colors.append(rgb(color))

    def quad(self,a,b,c,d,color):
        i=len(self.points)
        self.points.extend((a,b,c,d))
        self.faces.extend(((i,i+1,i+2),(i,i+2,i+3)))
        self.colors.extend([rgb(color)]*2)

    def box(self,x,y,z,w,d,h,color):
        assert min(w,d,h)>0,(x,y,z,w,d,h)
        a,b,c,d=[(x+w*i/2,y+d*j/2,z-h/2) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))]
        e,f,g,k=[(u,v,z+h/2) for u,v,_ in (a,b,c,d)]
        self.quad(a,b,f,e,color)
        self.quad(b,c,g,f,shade(color,.82))
        self.quad(c,d,k,g,shade(color,.77))
        self.quad(d,a,e,k,shade(color,.94))
        self.quad(e,f,g,k,shade(color,1.12))
        self.quad(d,c,b,a,shade(color,.57))

    def tube(self,a,b,r1,r2,color,sides=10):
        axis=norm(sub(b,a))
        u=norm(cross(axis,(1,0,0) if abs(axis[2])>.9 else (0,0,1)))
        v=cross(axis,u)
        for i in range(sides+1):
            theta=math.tau*i/sides
            n=add(mul(u,math.cos(theta)),mul(v,math.sin(theta)))
            p,q=add(a,mul(n,r1)),add(b,mul(n,r2))
            if i:
                col=shade(color,.79+.24*dot(n,(-.44,-.53,.72)))
                if not r2:self.tri(prev,p,b,col)
                else:self.quad(prev,p,q,top,col)
                if r1:self.tri(a,p,prev,shade(color,.63))
                if r2:self.tri(b,top,q,shade(color,1.09))
            prev,top=p,q

    def text(self,text,x,y,z,width,height,color,side='N'):
        import bpy
        curve=bpy.data.curves.new('Sign','FONT')
        curve.body=text
        curve.space_character=1.09
        obj=bpy.data.objects.new('Lettering',curve)
        bpy.context.collection.objects.link(obj)
        mesh=obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        points=np.array([v.co[:] for v in mesh.vertices])
        u,v=(points[:,:2]-points[:,:2].min(0)).T
        u=(u/u.max()-.5)*width
        v=(v/v.max()-.5)*height
        dx,dy={'N':(1,0),'S':(-1,0),'W':(0,1),'E':(0,-1)}[side]
        vs=np.column_stack((x+u*dx,y+u*dy,z+v)).tolist()
        for t in mesh.loop_triangles:
            a,b,c=t.vertices
            self.tri(vs[a],vs[b],vs[c],color)
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.curves.remove(curve)

    def bake(self,name):
        import bpy
        print(name, len(self.faces),'triangles',flush=True)
        points=world(np.asarray(self.points))
        for i in range(0,len(self.faces),150000):
            faces=np.asarray(self.faces[i:i+150000])
            colors=self.colors[i:i+150000]
            # Restrict palettes to a single 2048px map even for the leaf meshes.
            if len(set(colors))>65536:
                colors=[tuple(v & 248 for v in c) for c in colors]
            slots={c:j for j,c in enumerate(dict.fromkeys(colors))}
            size=math.ceil(math.sqrt(len(slots)))
            palette=np.zeros((size*size,4),np.float32)
            palette[:len(slots),:3]=np.array(list(slots))/255.
            palette[:,3]=1
            pixels=palette.reshape(size,size,4).repeat(8,0).repeat(8,1)
            image=bpy.data.images.new(name+' colors',width=size*8,height=size*8,alpha=False)
            image.pixels.foreach_set(pixels.ravel())
            image.update()
            image.pack()
            mat=bpy.data.materials.new(name)
            mat.use_nodes=True
            nodes=mat.node_tree.nodes
            tex=nodes.new('ShaderNodeTexImage')
            tex.image=image
            tex.interpolation='Closest'
            mat.node_tree.links.new(tex.outputs['Color'],nodes.get('Principled BSDF').inputs['Base Color'])
            ids=np.array([slots[c] for c in colors])
            uv=(np.column_stack((ids%size,ids//size))+.5)/size
            mesh=bpy.data.meshes.new(name)
            lo,hi=faces.min(),faces.max()+1
            mesh.from_pydata(points[lo:hi].tolist(),[],(faces-lo).tolist())
            mesh.update()
            mesh.materials.append(mat)
            mesh.uv_layers.new(name='Colors').data.foreach_set('uv',uv.repeat(3,0).astype('f').ravel())
            obj=bpy.data.objects.new(name,mesh)
            bpy.context.collection.objects.link(obj)
            yield obj

def subtract(poly,box):
    """Clip one convex polygon against six planes, interpolating UVs at seams."""
    for i,plane in enumerate(box):
        axis=i//2
        sign=1 if i%2==0 else -1
        outside=[]; inside=[]
        a=poly[-1]
        da=(a[axis]-plane)*sign
        for b in poly:
            db=(b[axis]-plane)*sign
            if da*db<0:
                p=a+(b-a)*(da/(da-db))
                outside.append(p)
                inside.append(p)
            if db>=0:inside.append(b)
            if db<=0:outside.append(b)
            a,da=b,db
        if len(outside)>=3:
            yield outside
        if len(inside)<3:return
        poly=inside

def trim(xyz,uv,faces,cuts):
    """Return replaced triangle mask and the surviving triangles at cut edges."""
    p=local(xyz)
    lo=p[faces].min(1)
    hi=p[faces].max(1)
    removed=np.zeros(len(faces),bool)
    candidates={}
    for box in cuts:
        mn,mx=box[::2],box[1::2]
        if (lo.min(0)>mx).any() or (hi.max(0)<mn).any():continue
        intersect=np.flatnonzero(((hi>=mn)&(lo<=mx)).all(1)&~removed)
        full=((lo[intersect]>=mn)&(hi[intersect]<=mx)).all(1)
        removed[intersect[full]]=True
        for idx in intersect[~full]:candidates.setdefault(idx,[]).append(box)
    rows=[]
    for idx,boxes in candidates.items():
        if removed[idx]:continue
        f=faces[idx]
        polys=[np.column_stack((p[f],uv[f]))]
        for box in boxes:
            polys=[part for poly in polys for part in subtract(poly,box)]
        removed[idx]=True
        for poly in polys:
            rows.extend((poly[0],poly[i-1],poly[i]) for i in range(2,len(poly)))
    data=np.asarray(rows).reshape(-1,3,5)
    data[:,:,:3]=world(data[:,:,:3])
    data=data.astype('f')
    a,b,c=data[:,:,:3].transpose(1,0,2)
    data=data[np.linalg.norm(np.cross(b-a,c-a),axis=1)>1e-7]
    return removed,data.reshape(-1,5)
