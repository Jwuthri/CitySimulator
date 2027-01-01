"""Ground-floor clearance for street-level motor roads in THA1 surveys."""
import io
import struct
from collections import defaultdict

import numpy as np
import shapely as shp


# The byte in FIT2 identifies the mesh treatment in BlockFit.cs.
UNCHANGED, SETBACK, SUPPORT, OVERHEAD = range(4)
CLEARANCE = 4.6


def streets(data):
    f = io.BytesIO(data)
    f.seek(36 + 2048**2 + 17 * 512**2)

    def size():
        return struct.unpack('<I', f.read(4))[0]

    for _ in range(size()):
        f.seek(4, 1)
        f.seek(f.read(1)[0], 1)
    for _ in range(size()):
        kind, _, _, height, direction, width, n, r, t = struct.unpack('<Bii3fHHi', f.read(29))
        if kind != 2 or height != 0 or width < 4:
            f.seek(8*n + 2*(r+t), 1)
            continue
        line = shp.LineString(np.frombuffer(f.read(8*n), '<f4').reshape((-1, 2)))
        f.seek(2*(r+t), 1)
        # MappedStreets.Offset, including narrow one-way streets. Both
        # passing positions are possible on a wide one-way carriageway.
        offset = 0 if direction and width < 6 else min(width*.25, 1.92)
        yield line, offset, width


def gantry(g, line, nearby, widths):
    # A small detached canopy over a motorway ramp, toll gate or square
    # needs a span to the verges. No post is allowed in a driving strip.
    p = g.representative_point()
    d = line.project(p)
    a = line.interpolate(max(0, d-1))
    b = line.interpolate(d+1)
    dx, dz = b.y-a.y, a.x-b.x
    length = np.hypot(dx, dz) or 1
    ends = []
    for sign in (-1, 1):
        for dist in np.arange(.6, 65, .25):
            q = shp.Point(p.x+sign*dx*dist/length, p.y+sign*dz*dist/length)
            if g.contains(q):
                continue
            if not np.any(shp.distance(nearby, q) < widths*.5+.28):
                ends.extend((q.x,q.y))
                break
        else:
            raise ValueError(f"No safe canopy support near {p}")
    return ends


def clear_streets(data, rows, patches, solids, valid):
    """Only adjust shells penetrated by a lane. Preserve upper storeys
    spanning a street and carve the side walls from the original solid."""
    lines, offsets, widths = zip(*streets(data))
    lines = np.asarray(lines, dtype=object)
    offsets = np.asarray(offsets)
    widths = np.asarray(widths)
    # The tree contains the corrected building pieces in survey order.
    keys = []
    footprints = []
    for owner, original in enumerate(rows):
        for part, (low, high, polygon) in enumerate(patches.get(owner, [original])):
            if low < CLEARANCE and high > .12:
                keys.append((owner, part))
                footprints.append(polygon)
    footprints = np.asarray(footprints, dtype=object)
    tree = shp.STRtree(footprints)
    # Continuous swept centrelines catch even a sliver at a tight bend or
    # tile boundary. Round caps cover lane transitions at intersections.
    road, body = tree.query(lines, predicate='dwithin', distance=offsets + .10)
    hits = defaultdict(list)
    for j, k in zip(road, body):
        hits[k].append(j)
    # At a party wall a second shell can be just outside the centre
    # line but still protrude into the car body. Include those neighbours
    # close to the collision, without cutting an entire long boulevard.
    impacted = np.unique(road)
    near, adjacent = tree.query(lines[impacted], predicate='dwithin', distance=offsets[impacted]+1.43)
    targets = defaultdict(set)
    for j, k in zip(road, body):
        targets[j].add(k)
    for ix, k in zip(near, adjacent):
        j = impacted[ix]
        if k not in targets[j] and any(footprints[k].distance(footprints[t]) < 5 for t in targets[j]):
            hits[k].append(j)
    by_owner = defaultdict(dict)
    for k, ids in hits.items():
        owner, part = keys[k]
        by_owner[owner][part] = sorted(ids)

    kinds = {}
    braces = {}
    road_tree = shp.STRtree(lines)
    count = [0]*4
    for owner, parts in sorted(by_owner.items()):
        result = []
        labels = []
        for part, (low, high, g) in enumerate(patches.get(owner, [rows[owner]])):
            if part not in parts:
                result.append((low, high, g))
                labels.append(UNCHANGED)
                continue
            ids = parts[part]
            # Space for the car body, mirror and an inset kerb. Use the
            # carriageway edge where it lies further out than that envelope.
            radius = np.maximum(offsets[ids]+1.31, widths[ids]*.5+.18)
            strip = shp.union_all(shp.buffer(lines[ids], radius, quad_segs=4,
                                            join_style='mitre', mitre_limit=1.6))
            outside = g.difference(strip)
            rounded = valid(shp.transform(outside, lambda xy: xy.astype('f4').astype('f8')))
            wings = [q for q in solids(rounded) if q.area >= .75 and q.area/q.length > .055]
            area = sum(q.area for q in wings)
            crosses = any(line.intersection(g).length > .5 for line in lines[ids])
            # Tall infill, station concourses and bridge-like slabs keep a
            # single original roof. Shallow clips become a street setback.
            covered = high >= CLEARANCE+.25 and (crosses or area < .72*g.area or len(wings)>1)
            if covered:
                result.append((CLEARANCE, high, g))
                labels.append(OVERHEAD)
            for q in wings:
                result.append((low, CLEARANCE if covered else high, q))
                labels.append(SUPPORT if covered else SETBACK)
            count[OVERHEAD if covered else SETBACK] += 1
            if not wings:
                count[SUPPORT if covered else UNCHANGED] += 1
                if covered:
                    nearest = min(ids, key=lambda j: lines[j].distance(g.representative_point()))
                    nearby = road_tree.query(g.representative_point().buffer(76))
                    braces[owner, g] = gantry(g, lines[nearest], lines[nearby], widths[nearby])
        order = sorted(range(len(result)), key=lambda j: (result[j][0], -result[j][2].area))
        patches[owner] = [result[j] for j in order]
        kinds[owner] = [labels[j] for j in order]
    print("Street fit",len(by_owner),"owners",count[SETBACK],"setbacks",
          count[OVERHEAD],"covered",count[SUPPORT],"whole deck",count[UNCHANGED],"fully clipped",flush=True)
    return kinds, braces

