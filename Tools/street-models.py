"""Bake the listed local Mint GLBs. Requires numpy, Pillow and meshoptimizer 0.2.30a0.
Run python3 Tools/street-models.py PATH_TO_GLBS from the project root.
Only the single-primitive, indexed GLBs in STREET-MODELS.md are supported.
"""
import io
import json
import struct
import sys
from pathlib import Path

import meshoptimizer
import numpy as np
from PIL import Image

source = Path(sys.argv[1])
target = Path("Assets/Resources/StreetModels")
target.mkdir(exist_ok=True)


def read(path):
    with path.open("rb") as file:
        magic, version, _, length, kind = struct.unpack("<4sIII4s", file.read(20))
        assert (magic, version, kind) == (b"glTF", 2, b"JSON")
        doc = json.loads(file.read(length))
        file.read(8)
        data = file.read()

    def view(index):
        v = doc['bufferViews'][index]
        start = v.get('byteOffset', 0)
        return data[start:start + v['byteLength']]

    def array(index):
        a = doc['accessors'][index]
        assert not a.get('byteOffset') and 'byteStride' not in doc['bufferViews'][a['bufferView']]
        dtype = {5123: '<u2', 5125: '<u4', 5126: '<f4'}[a['componentType']]
        return np.frombuffer(view(a['bufferView']), dtype=dtype).reshape(a['count'], -1)

    mesh = doc['meshes'][0]['primitives'][0]
    assert len(doc['nodes']) == 1 and len(doc['meshes'][0]['primitives']) == 1
    images = [Image.open(io.BytesIO(view(b['bufferView']))).convert('RGB') for b in doc['images']]
    attrs = mesh['attributes']
    return (*[array(attrs[x]).copy() for x in ['POSITION', 'NORMAL', 'TEXCOORD_0']],
            array(mesh['indices']).reshape(-1, 3), images)


def bake(index, name, dimensions):
    p, normal, uv, faces, images = read(source / (name + '.glb'))
    # Actors face +Z, lot fronts -Z. The truck was authored facing backwards.
    handedness = [-1, 1, 1] if (index < 16 or index >= 37) and index != 6 else [1, 1, -1]
    p *= handedness
    normal *= handedness
    faces = np.ascontiguousarray(faces[:, ::-1], dtype=np.uint32)
    uv[:, 1] = 1 - uv[:, 1]
    p -= (p.max(0) + p.min(0)) / 2
    p[:, 1] -= p[:, 1].min()
    size = np.ptp(p, axis=0)
    scale = dimensions / size if len(dimensions) == 3 else dimensions[0] / size[1]
    p *= scale
    normal /= scale
    normal /= np.maximum(.00001, np.linalg.norm(normal, axis=1, keepdims=True))
    if index == 88:
        # The cargo bike is supplied parked on its centre stand. Retract
        # the stand and align both wheel contact patches with the road.
        parked = (np.abs(p[:, 2]) < .44) & (p[:, 1] < .208)
        faces = np.ascontiguousarray(faces[~np.any(parked[faces], axis=1)])
        p[:, 1] -= .055 - .028 * p[:, 2]
    verts = np.column_stack((p, normal, uv)).astype('<f4')
    stem = target / f'{index:02}'
    with stem.with_suffix('.citymesh').open('wb') as out:
        def write(indices):
            used, local = np.unique(indices, return_inverse=True)
            assert len(used) < 65536
            out.write(struct.pack('<ii', len(used), indices.size))
            out.write(verts[used].tobytes())
            out.write(local.astype('<u2').tobytes())
        write(faces)
        reduced = np.empty(faces.size, dtype=np.uint32)
        count = meshoptimizer.simplify(reduced, faces.ravel(), p, target_index_count=6000, target_error=.023)
        write(reduced[:count])
    albedo, orm, nm = images
    pixels = 768 if index >= 37 else 1024 if index < 16 else 2048
    albedo.resize((pixels, pixels), Image.Resampling.LANCZOS).save(stem.with_name(stem.name + 'Color.jpg'), quality=95, subsampling=0)
    # Remap channels into a single linear sampler. Reconstruct tangent Z in the shader.
    side = 384 if index >= 37 else 512 if index < 16 else 1024
    r, g, _ = nm.resize((side, side), Image.Resampling.LANCZOS).split()
    _, rough, metal = orm.resize((side, side), Image.Resampling.LANCZOS).split()
    Image.merge('RGBA', (r, g, rough, metal)).save(stem.with_name(stem.name + 'Surface.png'))
    print(index, name, len(faces), count // 3)


for row in Path('STREET-MODELS.md').read_text().splitlines():
    if row.startswith('| ') and row[2].isdigit():
        index, link, size = [value.strip() for value in row.strip('|').split('|')]
        if len(sys.argv)>2 and int(index)<int(sys.argv[2]):
            continue
        bake(int(index), link.split(']')[0][1:], np.array(list(map(float, size.split()))))
