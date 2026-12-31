"""Local, offline inspection of a Map Export Bridge OBJ. Run inside Blender.
blender -b --disable-autoexec --python-exit-code 1 -P Tools/Maps/union_blender.py -- import|finish DIRECTORY
"""
import bpy, numpy as np
import sys, os, math, json, pathlib
from mathutils import Vector, Quaternion
from bl_ext.user_default.google_map_export_bridge import importer, obj_transform

phase, path=sys.argv[sys.argv.index("--")+1:]
root=pathlib.Path(path).resolve()
sys.path.insert(0,str(pathlib.Path(__file__).resolve().parent))
os.chdir(root)
raw=root/'UnionSquare.blend'
bpy.context.preferences.filepaths.save_version=0

def objects():
    return sorted((o for o in bpy.context.scene.objects if o.type=='MESH'),key=lambda o:o.name)

def read(seq,field,n,dtype):
    vals=np.empty((len(seq),n),dtype=dtype)
    seq.foreach_get(field,vals.ravel())
    return vals

def setup():
    sc=bpy.context.scene
    sc.unit_settings.system='METRIC'
    sc['source']='Google Earth · Union Square · San Francisco · private modelling reference'
    sc['target_latitude']=37.78793
    sc['target_longitude']=-122.4075
    for area in bpy.context.screen.areas:
        if area.type!='VIEW_3D':continue
        space=area.spaces.active
        space.overlay.show_overlays=False
        space.shading.type='SOLID'
        space.shading.light='FLAT'
        space.shading.color_type='TEXTURE'
        space.clip_end=5000
        space.clip_start=.25
        rv=space.region_3d
        rv.view_distance=245
        rv.view_location=(0,0,8)
        rv.view_rotation=Quaternion((0,0,1),.16) @ Quaternion((1,0,0),.57)
        rv.view_perspective='PERSP'

if phase=='import':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    src=next(root.glob('downloaded_files/obj/*/model.obj'))
    result=obj_transform.transform_obj(str(src),level_ground=True,trim_below=28,requested_level=20)
    print(vars(result),flush=True)
    print(importer.import_model(bpy.context,result.output_path,dict(collection_name="Union Square • Google Earth",lock_reference=False,shade_smooth=False)),flush=True)
    delta=Vector(((result.longitude+122.4075)*math.cos(math.radians(37.78793))*111195,(result.latitude-37.78793)*111195,0))
    vs=[];fs=[];n=0
    for o in objects():
        m=o.data
        m.transform(o.matrix_world)
        o.matrix_world.identity()
        xyz=read(m.vertices,"co",3,np.float32)
        xyz+=np.asarray(delta,dtype=np.float32)
        m.vertices.foreach_set('co',xyz.ravel())
        m.update()
        vs.append(xyz)
        fs.append(read(m.loop_triangles,'vertices',3,np.int32)+n)
        n+=len(xyz)
    vertices=np.concatenate(vs);faces=np.concatenate(fs)
    print('Mesh',vertices.shape,faces.shape,vertices.min(0),vertices.max(0),'offset',delta,flush=True)
    np.savez("preparing.npz",vertices=vertices,faces=faces)
    os.replace('preparing.npz','mesh.npz')
    setup()
    bpy.ops.wm.save_as_mainfile(filepath=str(raw),compress=True)
elif phase=='finish':
    # Keep the raw project immutable. Both models use the same UV islands.
    import struct
    from union_detail import Geometry,trim
    import union_post,union_west_south,union_east,union_park,union_cafe,union_streets
    from union_crown import make_crown
    bpy.ops.wm.open_mainfile(filepath=str(raw),load_ui=False,use_scripts=False)
    orig=np.load(root/'mesh.npz')['vertices']
    clean=np.load(root/'clean.npy',allow_pickle=False).astype('<f4')
    assert clean.shape==orig.shape and np.isfinite(clean).all()
    assert np.max(np.linalg.norm(clean-orig,axis=1))<3
    def bitmap(material):
        img=next((n.image for n in material.node_tree.nodes if n.type=='TEX_IMAGE' and n.image),None)
        if img is None:
            print('Untextured fragment:',material.name)
            return 1,1,bytes((154,146,136))
        data=pathlib.Path(bpy.path.abspath(img.filepath)).read_bytes()
        w,h,planes,bpp,codec=struct.unpack_from('<iiHHI',data,18)
        assert data[:2]==b'BM' and codec==0 and planes==1 and bpp==24 and w%4==0
        rgb=np.frombuffer(data,dtype=np.uint8,count=w*abs(h)*3,offset=struct.unpack_from('<I',data,10)[0]).reshape(abs(h),w,3)
        if h<0:rgb=rgb[::-1]
        return w,abs(h),rgb[:,:,::-1].tobytes()
    items=objects()
    repair=make_crown()
    repair.data.transform(repair.matrix_world)
    repair.matrix_world.identity()
    repair.data.update()
    from union_materials import materials as project_materials,road_materials
    with np.load(root/'elevations.npz') as maps:
        source={s:maps[s] for s in 'NSEW'}
        ppm=int(maps['ppm'])
    repairs=[repair]
    cuts=[]
    for name,part in [('Post Street',union_post),('Stockton Street',union_east),
                      ('Powell and Geary',union_west_south),('Plaza gardens',union_park),
                      ('Terrace café',union_cafe),('Streets and sidewalks',union_streets)]:
        g=Geometry()
        if part in (union_post,union_east,union_west_south):
            from post.survey import load_fronts
            fronts=load_fronts(root,name)
            cuts.extend(part.build(g,fronts=fronts))
            repairs.extend(project_materials(g,name,source,ppm,fronts))
        elif part==union_streets:
            cuts.extend(part.build(g,stockton=(root/'stockton-street.npz').is_file(),
                                   geary=(root/'geary-street.npz').is_file()))
        else:
            cuts.extend(part.build(g))
        if part==union_streets:repairs.extend(road_materials(g))
        if g.faces:repairs.extend(g.bake(name))
    items.extend(repairs)
    del g
    assert all(len(box)==6 and np.all(np.array(box[::2])<box[1::2]) for box in cuts)
    pos=tris=removed=0
    with open(root/'square.tmp','wb') as file:
        file.write(struct.pack('<4sI',b'USQ1',len(items)))
        for o in items:
            mesh=o.data
            updated=read(mesh.vertices,'co',3,np.float32)
            if o in repairs:
                # Each side has a fixed triangle buffer. Collapse only the
                # entirely new geometry to zero area in the unedited view.
                v=np.broadcast_to(updated[0],updated.shape)
            else:
                v=updated
                assert np.array_equal(v,orig[pos:pos+len(v)]),o.name
                updated=clean[pos:pos+len(v)]
                pos+=len(v)
                mesh.vertices.foreach_set('co',np.ascontiguousarray(updated).ravel())
                mesh.update()
            # Export indexed corners. A single position can have distinct
            # texture coordinates on the two sides of an island boundary.
            t=read(mesh.loop_triangles,'loops',3,np.int32)
            vi=read(mesh.loops,'vertex_index',1,np.int32).ravel()
            uvs=read(mesh.uv_layers.active.data,'uv',2,np.float32)
            materials=np.unique(read(mesh.polygons,'material_index',1,np.int32))
            assert len(materials)==1
            material=mesh.materials[materials[0]]
            if o in repairs:
                image=next(n.image for n in material.node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
                w,h=image.size
                rgba=np.empty(w*h*4,np.float32)
                image.pixels.foreach_get(rgba)
                color=rgba.reshape(-1,4)[:,:3].clip(0,1)
                srgb=color  # Palette entries are already encoded as display RGB.
                rgb=np.rint(srgb*255).astype(np.uint8).tobytes()
            else:
                w,h,rgb=bitmap(material)
            key=np.column_stack((vi,uvs.view(np.int32)))
            _,sel,idx=np.unique(key,axis=0,return_index=True,return_inverse=True)
            meshindices=idx.ravel()[t]
            ids=vi[sel]
            before,after,uv=v[ids],updated[ids],uvs[sel]
            if o not in repairs:
                # Trim only the isolated damaged scan above the pedestal.
                inside=(np.linalg.norm(v[:,:2]-(-2.10,1.30),axis=1)<5)&(v[:,2]>8.5)
                cut=inside[vi[t]].all(axis=1)
                removed+=int(cut.sum())
                changes,frags=trim(after,uv,meshindices,cuts)
                cut|=changes
                if cut.any():
                    # Duplicate the cut face corners so shared shaft vertices stay in place.
                    old=meshindices[cut].ravel()
                    meshindices[cut]=np.arange(len(before),len(before)+len(old)).reshape(-1,3)
                    before=np.vstack((before,before[old]))
                    after=np.vstack((after,np.tile([-2.08,1.24,25.0],(len(old),1))))
                    uv=np.vstack((uv,uv[old]))
                    assert len(mesh.polygons)==len(t)
                    if len(frags):
                        first=len(before)
                        meshindices=np.vstack((meshindices,np.arange(first,first+len(frags)).reshape(-1,3)))
                        before=np.vstack((before,np.broadcast_to(frags[0,:3],(len(frags),3))))
                        after=np.vstack((after,frags[:,:3]))
                        uv=np.vstack((uv,frags[:,3:]))
                    keep=np.concatenate((~cut,np.ones(len(frags)//3,bool)))
                    if keep.any():
                        indices=meshindices[keep]
                        used,inv=np.unique(indices.ravel(),return_inverse=True)
                        replacement=bpy.data.meshes.new(mesh.name+' trimmed')
                        replacement.from_pydata(after[used].tolist(),[],inv.reshape(-1,3).tolist())
                        replacement.materials.append(material)
                        replacement.update()
                        layer=replacement.uv_layers.new()
                        layer.data.foreach_set('uv',uv[indices].astype('f').ravel())
                        o.data=replacement
                    else:
                        bpy.data.objects.remove(o,do_unlink=True)
            assert len(before)<=500000 and meshindices.size<=3000000
            tris+=len(meshindices)
            file.write(struct.pack('<4I',w,h,len(before),meshindices.size))
            file.write(rgb)
            for xyz in (before,after):
                file.write(xyz[:,[0,2,1]].astype('<f4').tobytes())
            file.write(uv.astype('<f4').tobytes())
            file.write(meshindices.astype('<i4').tobytes())
    assert pos==len(clean) and removed==194
    print('Original crown triangles replaced',removed,'new faces',len(repair.data.loop_triangles))
    setup()
    bpy.context.scene['processing']='LUNA • Google Earth and available Street View elevations • palms and gardens • terrace café • Dewey Monument • source UVs retained elsewhere'
    bpy.ops.wm.save_as_mainfile(filepath=str(root/'UnionSquare-LUNA.blend'),compress=True)
    os.replace(root/'square.tmp',root/'square.usq')
    print('Exported',len(items),'tiles',pos,'positions',tris,'triangles')
else: raise ValueError(phase)
