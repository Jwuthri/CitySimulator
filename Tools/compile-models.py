"""Compile the five local exports for the desktop player. Requires numpy and Pillow 12."""
from pathlib import Path
import io
import json
import struct
import zipfile
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / 'citystate-metropolis-full-package/citystate-models-zips'
OUT = ROOT / 'Assets/StreamingAssets/CityKits'
OUT.mkdir(exist_ok=True, parents=True)
SIZE = 1024
entries = {}
for path in sorted(SRC.glob('*.zip')):
    bundle = zipfile.ZipFile(path)
    for item in bundle.namelist():
        if item.endswith('/contract.json'):
            entries[item.split('/',1)[1].rsplit('/',1)[0]] = bundle
assert len(entries)==121
layers = ['shared-prop-texture'] + [k for k in sorted(entries)
    if k.startswith(('building/','vehicle/')) and 'Landfill' not in k]
entries[layers[0]]=entries['prop/Bench']

def data(key, name):
    return entries[key].read('citystate-models/'+key+'/'+name)

def atlas(key, layer):
    prefix='Prop_0_' if layer==0 else ''
    def load(name):
        image=Image.open(io.BytesIO(data(key,prefix+name+'.png')))
        return np.asarray(image.convert('RGBA').resize((SIZE,SIZE),Image.Resampling.LANCZOS),np.float32)
    rgb=load('albedo')[:,:,:3]
    mask=load('mask')
    rgb*=.64+.36*mask[:,:,1:2]/255
    alpha=mask[:,:,3]
    if key.startswith('vehicle/'):
        try:
            t=load('colorMask')[:,:,0:1]/255
            paint={'Akio':0x267a84,'Gorilla':0xe9e3d6,'Martian':0x536875,'Southpole':0xe7aa30,
                   'Techno':0x34516f,'Optimium':0xe8e5db,'Deceiver':0x39739c,'DiSavoia_Coupe':0xc34236,'Uranus':0x839585}
            rgb*=1+t*(np.array(bytes_rgb(paint[key.split('/')[1]]))/255-1)
        except KeyError:
            if key.split('/')[1] not in ('Police','Schoolbus','GarbageTruck','Ambulance'): raise
        alpha=load('emissive')[:,:,:3].max(axis=2)
    elif layer:
        try:
            t=load('tint')[:,:,:3]/255
        except KeyError:
            t=np.zeros_like(rgb)
        school='School' in key or 'Elementary' in key
        accent=0x28878c if 'Hospital' in key else 0xb95b38 if school else [0x325565,0x955a40,0x497574][layer%3]
        roof=[0x6b727a,0x994e3c,0x526371,0x7d6760][layer%4]
        wall=0xe4a27f if school else [0xffefd6,0xf4f0e9,0xe1cfb7,0xdddcd4][layer%4]
        for j,color in enumerate((accent,roof,wall)):
            rgb*=1+t[:,:,j:j+1]*(np.array(bytes_rgb(color))/255-1)
        rgb*=1.16
    rgba=np.dstack((rgb,alpha)).clip(0,255).astype('uint8')
    return Image.fromarray(rgba).transpose(Image.Transpose.FLIP_TOP_BOTTOM)

def bytes_rgb(c):
    return [c>>16,c>>8&255,c&255]

def compress(out, image):
    size=image.width
    while size:
        tmp=io.BytesIO()
        image.save(tmp,'DDS',pixel_format='DXT5')
        raw=tmp.getvalue()[128:]
        assert len(raw)==max(4,size)**2
        out.write(raw)
        size//=2
        # Alpha stores material data, not opacity. Premultiplied RGBA
        # filtering discards paint wherever the emissive mask is zero.
        if size:
            image=Image.merge('RGBA',tuple(channel.resize((size,size),Image.Resampling.BOX)
                for channel in image.split()))

def parse(raw):
    fields={b'v':[],b'vn':[],b'vt':[],b'f':[]}
    for line in raw.splitlines():
        k,_,v=line.partition(b' ')
        if k in fields:fields[k].append(v)
    if not fields[b'f']:return None
    def values(k,w):
        return np.fromstring(b' '.join(fields[k]),dtype='<f4',sep=' ').reshape(-1,w)
    face=np.fromstring(b' '.join(fields[b'f']).replace(b'/',b' '),dtype='<i4',sep=' ').reshape(-1,3)-1
    corners,indices=np.unique(face,axis=0,return_inverse=True)
    indices=indices.reshape(-1,3).astype('<i4')
    p=values(b'v',3)[corners[:,0]]
    uv=values(b'vt',2)[corners[:,1]]
    n=values(b'vn',3)[corners[:,2]]
    # Choose winding using the supplied split normals, even on mirrored parts.
    a,b,c=p[indices].transpose(1,0,2)
    reverse=(np.cross(b-a,c-a)*n[indices].sum(1)).sum(1)<0
    indices[reverse]=indices[reverse,::-1]
    vertices=np.hstack((p,n,uv))
    assert np.isfinite(vertices).all() and np.min(face)>=0
    return vertices,indices

def export(out,key):
    folder='citystate-models/'+key+'/'
    contract=json.loads(data(key,'contract.json'))
    parts={}
    def part(name,filename):
        mesh=parse(data(key,filename))
        if mesh is not None:parts[name]=mesh
    if key.startswith('building/'):
        for slot in contract['slots']:
            name=slot['id']
            source=slot['aliasOf'] or name
            part(name,source+'.obj')
            if folder+source+'_LOD1.obj' in entries[key].NameToInfo:
                part(name+'~',source+'_LOD1.obj')
    elif key.startswith('vehicle/'):
        part('body','body.obj')
        if contract['lod1Triangles']:part('body~','body_LOD1.obj')
        for end in ('front','rear'):
            part(end,end+'Wheels.obj')
            if end in parts:
                axle=contract[end+'Axle']
                parts[end][0][:,:3]+=[-axle['x'],axle['y'],axle['z']]
    else:
        files=sorted(n[len(folder):] for n in entries[key].namelist() if n.startswith(folder) and n.endswith('.obj'))
        for j,name in enumerate(files):part(str(j),name)
    assert parts,key
    layer=layers.index(key) if key in layers else 0
    def string(s):
        b=s.encode()
        assert len(b)<128
        out.write(bytes([len(b)])+b)
    string(key)
    out.write(struct.pack('<ii',layer,len(parts)))
    for name,(v,f) in parts.items():
        string(name)
        out.write(struct.pack('<ii',len(v),f.size))
        out.write(v.tobytes())
        out.write(f.tobytes())
    return len(parts)

def export_details():
    """An optional companion keeps the original atlas and mesh IDs intact."""
    for tex in ('mask.png', 'normal.png'):
        if data('building/Landfill SetA', tex) != data(layers[0], 'Prop_0_'+tex):
            raise ValueError('The landfill requires its own atlas')
    with (OUT/'fittings.tmp').open('wb') as out:
        out.write(struct.pack('<3i',0x46495431,len(layers),512))
        count = 0
        def string(s):
            b = s.encode()
            assert len(b)<128
            out.write(bytes([len(b)])+b)
        for key in sorted(k for k in entries if k.startswith('building/')):
            for slot in json.loads(data(key,'contract.json'))['slots']:
                points=slot.get('templateAnchors',[])
                if not points: continue
                string(key)
                string(slot['id'])
                out.write(struct.pack('<i',len(points)))
                for a in points:
                    p=a['position']
                    string(a['type'])
                    out.write(struct.pack('<5f',p['x'],p['z'],-p['y'],a['rotationZ'],a['size']))
                    count += 1
        string('')
        print('Fittings',count,flush=True)
        for i,key in enumerate(layers):
            def load(name):
                img=Image.open(io.BytesIO(data(key,('Prop_0_' if i==0 else '')+name+'.png')))
                # Channels are independent data. Do not multiply by smoothness.
                return tuple(c.resize((512,512),Image.Resampling.BOX) for c in img.convert('RGBA').split())
            try: nx,ny,*_=load('normal')
            except KeyError: nx=ny=Image.new('L',(512,512),128)
            metal,_,coat,gloss=load('mask')
            # DXT5 puts the higher precision Y component in alpha. For cars,
            # pack the gloss and clear-coat responses into one specular lobe.
            if key.startswith('vehicle/'):
                gloss=Image.blend(gloss,coat,0.27)
            image=Image.merge('RGBA',(nx,gloss,metal,ny)).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
            compress(out,image)
    (OUT/'fittings.tmp').replace(OUT/'fittings.bin')

def export_pigments():
    # Optional neutral body and independent mask. Keep the original paint
    # atlas for previews, municipal liveries and cities using fixed colors.
    keys = [k for k in layers if k.startswith('vehicle/') and
            'citystate-models/'+k+'/colorMask.png' in entries[k].namelist()]
    with (OUT/'pigments.tmp').open('wb') as out:
        out.write(struct.pack('<iii',0x50494731,len(keys),512))
        for key in keys:
            def channel(name):
                return Image.open(io.BytesIO(data(key,name+'.png'))).convert('RGB').resize((512,512),Image.Resampling.LANCZOS)
            rgb=np.asarray(channel('albedo'),np.float32)
            rgb*=.64+.36*np.asarray(channel('mask'),np.float32)[:,:,1:2]/255
            image=Image.fromarray(rgb.clip(0,255).astype('uint8'))
            image.putalpha(channel('colorMask').getchannel('R'))
            out.write(struct.pack('<i',layers.index(key)+1))
            compress(out,image.transpose(Image.Transpose.FLIP_TOP_BOTTOM))
    (OUT/'pigments.tmp').replace(OUT/'pigments.bin')
    print('Compiled',len(keys),'vehicle paint masks')

if __name__=='__main__':
    import sys
    export_pigments()
    if '--pigments' in sys.argv:
        sys.exit(0)
    export_details()
    if '--details' in sys.argv:
        sys.exit(0)
    with (OUT/'meshes.tmp').open('wb') as out:
        out.write(struct.pack('<iiii',0x43495431,len(entries)-1,len(layers),SIZE))
        total=sum(export(out,k) for k in sorted(entries) if k!=layers[0])
    print('Compiled',total,'parts',flush=True)
    with (OUT/'paint.tmp').open('wb') as out:
        for i,key in enumerate(layers):
            print(i,key,flush=True)
            compress(out,atlas(key,i))
    for name in ['paint','meshes']:
        (OUT/(name+'.tmp')).replace(OUT/(name+'.bin'))
