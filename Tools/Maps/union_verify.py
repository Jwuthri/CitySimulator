"""Blender batch check for the local Union Square pair and game comparison file."""
from pathlib import Path
import bpy, os, numpy as np, struct
base=Path(os.environ.get("MODEL","Build/inputs/UnionSquare")).resolve()
raw=np.load(base/'mesh.npz'); clean=np.load(base/'clean.npy')
v=raw['vertices']; t=raw['faces']
newcount=0
for name,xyz in [('UnionSquare.blend',v),('UnionSquare-LUNA.blend',clean)]:
    bpy.ops.wm.open_mainfile(filepath=str(base/name),use_scripts=False,load_ui=False)
    assert all(os.path.isfile(bpy.path.abspath(img.filepath)) for img in bpy.data.images if img.filepath and not img.packed_file)
    scanned=[]; rebuilt=[]
    for o in sorted(bpy.context.scene.objects,key=lambda x:x.name):
        if o.type!='MESH': continue
        m=o.data
        verts=np.empty((len(m.vertices),3),np.float32);m.vertices.foreach_get('co',verts.ravel())
        trips=np.empty((len(m.loop_triangles),3),np.int32);m.loop_triangles.foreach_get('vertices',trips.ravel())
        assert m.uv_layers.active is not None
        if o.name.startswith('planet_'): scanned.append(verts[trips])
        else:rebuilt.append(verts[trips])
    if rebuilt:
        newcount=sum(map(len,rebuilt))
        rebuilt_blend=np.concatenate(scanned+rebuilt)
        for prefix in ['Dewey','Post Street','Stockton Street','Powell and Geary','Plaza gardens','Terrace café']:
            assert any(o.name.startswith(prefix) for o in bpy.context.scene.objects),prefix
    else:assert np.array_equal(np.concatenate(scanned),xyz[t])
    print(name,'source faces',sum(map(len,scanned)),'rebuilt faces',sum(map(len,rebuilt)),'textures resolved')
assert newcount>0
with open(base/'square.usq','rb') as f:
    magic,n=struct.unpack('<4sI',f.read(8));assert magic==b'USQ1'
    rawN=cleanN=0
    for i in range(n):
        w,h,nv,ni=struct.unpack('<4I',f.read(16))
        assert 0<nv<=500000 and ni%3==0 and ni<=3000000 and 0<w<=2048 and 0<h<=2048
        f.seek(w*h*3,1)
        src=np.fromfile(f,'<f4',nv*3).reshape(-1,3)
        dst=np.fromfile(f,'<f4',nv*3).reshape(-1,3)
        uv=np.fromfile(f,'<f4',nv*2).reshape(-1,2)
        faces=np.fromfile(f,'<i4',ni).reshape(-1,3)
        assert faces.min()>=0 and faces.max()<nv and np.isfinite(src).all() and np.isfinite(dst).all() and np.isfinite(uv).all()
        def valid(a):
            x,y,z=a[faces].transpose((1,0,2))
            return a[faces][np.linalg.norm(np.cross(y-x,z-x),axis=1)>0][:,:,[0,2,1]]
        before,after=valid(src),valid(dst)
        assert np.array_equal(before,v[t[rawN:rawN+len(before)]])
        rawN+=len(before)
        cleanN+=len(after)
    assert not f.read(1)
    a,b,c=rebuilt_blend.transpose(1,0,2)
    expected=int((np.linalg.norm(np.cross(b-a,c-a),axis=1)>0).sum())
    print('Preview nondegenerate faces',rawN,cleanN,'expected',len(t),expected)
    assert rawN==len(t) and cleanN==expected
