"""Prepare a geometry-only correction table without changing city or parcel indices."""
from pathlib import Path
import gzip
import hashlib
import io
import struct
import sys

import mapbox_earcut as earcut
import numpy as np
import shapely as shp


def buildings(data, city):
    f = io.BytesIO(data)
    assert struct.unpack("<4si", f.read(8)) == (b"THA1", city)
    f.seek(36 + 2048**2 + 17 * 512**2)
    def count():
        return struct.unpack("<I", f.read(4))[0]
    for _ in range(count()):
        f.seek(4, 1)
        f.seek(f.read(1)[0], 1)
    for _ in range(count()):
        kind, tile, seed, top, bottom, _, n, r, t = struct.unpack("<Bii3fHHi", f.read(29))
        if kind != 1:
            f.seek(8*n + 2*(r+t), 1)
            continue
        pts = np.frombuffer(f.read(8*n), "<f4").reshape((-1, 2))
        offsets = np.frombuffer(f.read(2*r), "<u2")
        f.seek(t*2, 1)
        shell, *holes = np.split(pts, offsets[1:])
        yield (bottom, top, shp.Polygon(shell, holes))


def solids(g):
    if g.is_empty:
        return
    if g.geom_type == 'Polygon':
        yield g
    elif hasattr(g, "geoms"):
        for part in g.geoms:
            yield from solids(part)


def pairs(rows):
    # Shared walls, courtyards and vertically disjoint storeys are legitimate.
    bottom, top, polygons = zip(*rows)
    bottom, top = np.asarray(bottom), np.asarray(top)
    polys = np.array(polygons, dtype=object)
    a, b = shp.STRtree(polys).query(polys)
    take = (a < b) & (top[a] > bottom[b]) & (top[b] > bottom[a])
    a, b = a[take], b[take]
    # Exclude boundary-only touches before computing the intersection area.
    take = shp.relate_pattern(polys[a], polys[b], "2********")
    a, b = a[take], b[take]
    area = shp.area(shp.intersection(polys[a], polys[b]))
    return [(int(i), int(j), float(v)) for i,j,v in zip(a,b,area) if v > .0001]


def valid(g):
    return g if g.is_valid else shp.make_valid(g)


def fix(rows):
    bad = set()
    for i,(low,high,g) in enumerate(rows):
        if not g.is_valid:
            rows[i] = low, high, valid(g)
            bad.add(i)
    conflicts = pairs(rows)
    def rank(i):
        low, high, shape = rows[i]
        return high, low, shape.area, -i
    cuts = {}
    for a,b,_ in conflicts:
        loser,winner = sorted((a,b),key=rank)
        cuts.setdefault(loser,[]).append(winner)
    patches = {}
    for i in sorted(set(cuts)|bad):
        pieces = [rows[i]]
        # A raised tower can cover a plinth. Keep the plinth under it and
        # trim the roof to the underside instead of punching a vertical hole.
        for j in sorted(cuts.get(i,()),key=rank,reverse=True):
            floor, roof, obstacle = rows[j]
            following = []
            for low, high, g in pieces:
                if floor >= high or not g.intersects(obstacle):
                    following.append((low,high,g))
                    continue
                outside = g.difference(obstacle.buffer(.014, join_style='mitre',mitre_limit=2))
                following.extend((low, high, p) for p in solids(outside) if p.area>=.75)
                if floor-low>.1:
                    under = g.intersection(obstacle)
                    following.extend((low, floor, p) for p in solids(under) if p.area>=.75)
            pieces=following
        result=[]
        for low,high,g in pieces:
            for p in solids(valid(shp.transform(g,lambda pts: pts.astype('f4').astype('f8')))):
                if p.area>=.75 and p.area/p.length>.055:
                    result.append((low,high,p))
        patches[i]=sorted(result,key=lambda x:x[2].area,reverse=True)
    return patches, conflicts


def encode(piece):
    base,top,g=piece
    rings=[np.asarray(r.coords[:-1],dtype='<f4') for r in (g.exterior,*g.interiors)]
    points=np.concatenate(rings)
    ends=np.cumsum([len(r) for r in rings],dtype=np.uint32)
    faces=earcut.triangulate_float64(points.astype('f8'),ends)
    assert len(points)<65536 and len(faces)>=3 and len(faces)%3==0
    return (struct.pack('<ffHHi',base,top,len(points),len(rings),len(faces))
            +points.tobytes()+np.r_[0,ends[:-1]].astype('<u2').tobytes()
            +faces.astype('<u2').tobytes())


def prepare(folder,city):
    data=(folder/f'{city}.city').read_bytes()
    rows=list(buildings(data,city))
    patches,before=fix(rows)
    from street_fit import clear_streets
    kinds,braces=clear_streets(data,rows,patches,solids,valid)
    # Rounding newly cut edges to the player's float coordinates can
    # reintroduce thin wedges on long party walls. Recheck the actual
    # stored vertices, tracking ownership through every split.
    for iteration in range(5):
        owners=[];after=[]
        for i,row in enumerate(rows):
            parts=patches.get(i,[row])
            owners.extend([i]*len(parts));after.extend(parts)
        remaining=pairs(after)
        if not remaining:
            break
        if iteration==4:
            raise ValueError(f"{city}: unresolved volume conflicts {remaining[:3]}")
        updates={}
        for a,b,area in remaining:
            if after[a][1]>after[b][1]:
                a,b=b,a
            updates.setdefault(a,[]).append(after[b][2])
        redo={owners[a] for a in updates}
        labels=[label for i in range(len(rows)) for label in kinds.get(i,[0]*len(patches.get(i,[None])))]
        for i in redo:
            patches[i]=[]
            kinds[i]=[]
        for k,(low,high,p) in enumerate(after):
            i=owners[k]
            if i not in redo:
                continue
            for obstacle in updates.get(k,()):
                p=p.difference(obstacle.buffer(.025*(2**iteration),quad_segs=4))
            rounded=valid(shp.transform(p,lambda x:x.astype('f4').astype('f8')))
            for q in solids(rounded):
                if q.area>=.75:
                    patches[i].append((low,high,q))
                    kinds[i].append(labels[k])
    print(city,len(rows),'before',len(before),round(sum(p[2] for p in before),1),
          'patched',len(patches),'suppressed',sum(not p for p in patches.values()),
          'after',len(remaining),round(sum(p[2] for p in remaining),3),flush=True)
    out=io.BytesIO()
    out.write(b'FIT2'+hashlib.sha256(data).digest()+struct.pack('<i',len(patches)))
    for index, pieces in patches.items():
        out.write(struct.pack('<iH',index,len(pieces)))
        labels=kinds.get(index,[0]*len(pieces))
        if len(labels)!=len(pieces):
            raise ValueError(f"Missing street treatment for building {index}")
        for label,piece in zip(labels,pieces):
            support=braces.get((index,piece[2])) if label==3 else None
            if support is not None:
                out.write(struct.pack('<B4f',4,*support))
            else:
                out.write(bytes([label]))
            out.write(encode(piece))
    dst=folder/f'{city}.fit'
    tmp=dst.with_suffix('.fit.part')
    tmp.write_bytes(gzip.compress(out.getvalue(),compresslevel=5,mtime=0))
    tmp.replace(dst)


if __name__=='__main__':
    for key in map(int,sys.argv[1:] or range(5,12)):
        prepare(Path('Assets/StreamingAssets/Regions'),key)

