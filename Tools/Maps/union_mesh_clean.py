"""Conservative local cleanup of a triangulated photogrammetry mesh.

Preserves original vertex order and UV indexing. Run with system Python, NumPy
and SciPy. The input must contain vertices (N,3) and faces (M,3).
"""
import argparse
import json
import time
from pathlib import Path

import numpy as np
from scipy import sparse
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-20)


def graph_components(n, pairs):
    if not len(pairs):
        return n, np.arange(n, dtype=np.int32)
    g = sparse.coo_matrix((np.ones(len(pairs), np.uint8),
                           (pairs[:, 0], pairs[:, 1])), shape=(n, n)).tocsr()
    return connected_components(g, directed=False)


def weld(vertices, tolerance):
    # Quantization eliminates exact duplicates before the proximity search.
    keys = np.rint(vertices / tolerance).astype(np.int64)
    _, first, inverse = np.unique(keys, axis=0, return_index=True, return_inverse=True)
    reps = vertices[first]
    pairs = cKDTree(reps).query_pairs(tolerance, output_type="ndarray")
    if len(pairs):
        _, labels = graph_components(len(reps), pairs)
        _, first = np.unique(labels, return_index=True)
        reps = reps[first]
        inverse = labels[inverse]
    return reps.astype(np.float64), inverse


def fitted_plane(points, weights):
    total = weights.sum()
    center = (points * weights[:, None]).sum(axis=0) / max(total, 1e-20)
    p = points - center
    covariance = (p * weights[:, None]).T @ p / max(total, 1e-20)
    _, vectors = np.linalg.eigh(covariance)
    return center, vectors[:, 0]


def percentile(a, qs):
    return [round(float(x), 5) for x in np.percentile(a, qs)] if len(a) else []


def clean(vertices, faces, limit):
    v, inverse = weld(vertices.astype(np.float64), .008)
    f = inverse[faces]
    n = len(v)
    a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
    cross = np.cross(b - a, c - a)
    double_area = np.linalg.norm(cross, axis=1)
    valid = double_area > 1e-8
    face_normal = cross / np.maximum(double_area[:, None], 1e-20)
    # Edge incidence on welded topology finds open tile seams and nonmanifold
    # edges. These vertices are fixed, including a small surrounding margin.
    edges = np.concatenate((f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]))
    edges.sort(axis=1)
    edges = edges[edges[:, 0] != edges[:, 1]]
    edge_keys = edges[:, 0].astype(np.int64) * n + edges[:, 1]
    edge_keys, counts = np.unique(edge_keys, return_counts=True)
    edges = np.column_stack((edge_keys // n, edge_keys % n)).astype(np.int32)
    boundary = np.unique(edges[counts != 2].ravel())
    fixed = np.zeros(n, dtype=bool)
    fixed[boundary] = True

    normals = np.zeros((n, 3))
    mass = np.zeros(n)
    for col in range(3):
        idx = f[:, col]
        mass += np.bincount(idx, weights=double_area, minlength=n)
        for axis in range(3):
            normals[:, axis] += np.bincount(idx, weights=cross[:, axis], minlength=n)
    coherence = np.linalg.norm(normals, axis=1) / np.maximum(mass, 1e-20)
    normals = unit(normals)
    # Near-vertical walls, near-horizontal roofs/roads. Keep sloped details,
    # sharp edges and badly supported vertices untouched.
    kind = np.zeros(n, np.uint8)
    kind[(np.abs(normals[:, 2]) >= .90) & (coherence > .84)] = 1
    kind[(np.abs(normals[:, 2]) <= .32) & (coherence > .84)] = 2
    dots = np.einsum("ij,ij->i", normals[edges[:, 0]], normals[edges[:, 1]])
    ok = ((kind[edges[:, 0]] != 0) &
          (kind[edges[:, 0]] == kind[edges[:, 1]]) &
          (dots > np.cos(np.deg2rad(23))))
    ok &= ~fixed[edges[:, 0]] & ~fixed[edges[:, 1]]
    _, labels = graph_components(n, edges[ok])
    sizes = np.bincount(labels, minlength=n)
    order = np.argsort(labels, kind="stable")
    starts = np.cumsum(sizes) - sizes

    patches = []
    for label in np.flatnonzero(sizes >= 30):
        ids = order[starts[label]:starts[label] + sizes[label]]
        ids = ids[kind[ids] != 0]
        if len(ids) < 30:
            continue
        pts = v[ids]
        # Clamp area influence so a large triangle cannot dominate the fit.
        w = np.maximum(mass[ids], 1e-10)
        w = np.minimum(w, np.percentile(w, 90))
        center, normal = fitted_plane(pts, w)
        typ = int(kind[ids[0]])
        # Refit using a bounded robust residual weight.
        for _ in range(3):
            dist = np.abs((pts - center) @ normal)
            scale = max(.055, float(np.median(dist)) * 2.8)
            robust = np.minimum(1, scale / np.maximum(dist, 1e-12)) ** 2
            center, normal = fitted_plane(pts, w * robust)
        dist = np.abs((pts - center) @ normal)
        if typ == 1 and abs(normal[2]) < .90:
            continue
        if typ == 2 and abs(normal[2]) > .32:
            continue
        if np.percentile(dist, 90) > .65:
            continue
        spread = np.linalg.norm(np.ptp(pts, axis=0))
        if spread < 1.5:
            continue
        patches.append((ids, center, normal, typ, spread, float(w.sum() / 6)))

    # Estimate orthogonal street axes from well-supported vertical planes.
    # A weak global vote leaves the observed directions unchanged.
    moment = 0j
    weight = 0.
    for _, _, normal, typ, spread, area in patches:
        if typ != 2 or spread < 3 or area < 5:
            continue
        angle = np.arctan2(normal[1], normal[0])
        vote = min(area, 200)
        moment += vote * np.exp(4j * angle)
        weight += vote
    confidence = abs(moment) / weight if weight else 0.
    axis = float(np.angle(moment) / 4) if weight else 0.

    delta = np.zeros_like(v)
    used = np.zeros(n, bool)
    aligned = 0
    accepted = [0, 0]
    # Vertices next to an open boundary are faded to protect tile seams.
    seam_dist = None
    if len(boundary):
        seam_dist = cKDTree(v[boundary]).query(v, k=1)[0]
    for ids, center, normal, typ, spread, area in patches:
        if typ == 2 and confidence > .58 and area >= 8 and spread >= 3:
            ang = float(np.arctan2(normal[1], normal[0]))
            target = axis + round((ang - axis) / (np.pi / 2)) * (np.pi / 2)
            diff = (target - ang + np.pi) % (2 * np.pi) - np.pi
            if abs(diff) < np.deg2rad(5):
                # Limit the rotation according to the patch's physical extent.
                turn = np.clip(diff, -.35 / max(spread * .5, 1),
                                      .35 / max(spread * .5, 1))
                ang += turn
                nz = normal[2]
                xy = np.sqrt(1 - nz * nz)
                normal = np.array([xy * np.cos(ang), xy * np.sin(ang), nz])
                aligned += 1
        pts = v[ids]
        residual = (pts - center) @ normal
        # Suppress outliers and fade near exposed edges. No tangential motion.
        strength = .84 * np.minimum(1, .48 / np.maximum(np.abs(residual), 1e-12)) ** 2
        if seam_dist is not None:
            strength *= np.clip((seam_dist[ids] - .025) / .23, 0, 1)
        shift = np.clip(-residual * strength, -limit, limit)
        delta[ids] = shift[:, None] * normal
        used[ids] = True
        accepted[typ - 1] += 1
    delta[fixed] = 0

    # Fit small overlapping neighborhoods on the welded point cloud where
    # topology alone does not form a large patch. Reject adjacent surfaces
    # using their normals, depth and plane support. Process in bounded batches.
    candidates = np.flatnonzero((kind != 0) & ~fixed & ~used)
    local_vertices = 0
    tree = cKDTree(v)
    for start in range(0, len(candidates), 12000):
        ids = candidates[start:start + 12000]
        distance, neighbors = tree.query(v[ids], k=min(32, n),
                                         distance_upper_bound=1.8)
        exists = neighbors < n
        neighbors = np.minimum(neighbors, n - 1)
        direction = np.einsum("bki,bi->bk", normals[neighbors], normals[ids])
        offsets = v[neighbors] - v[ids, None, :]
        depth = np.abs(np.einsum("bki,bi->bk", offsets, normals[ids]))
        allowed = (exists & (kind[neighbors] == kind[ids, None]) &
                   (direction > .91) & (depth < .62))
        w = np.where(allowed, np.exp(-np.minimum(distance, 10) ** 2 / 1.8), 0)
        total = w.sum(axis=1)
        center = np.einsum("bk,bki->bi", w, offsets) / np.maximum(total[:, None], 1e-20)
        centered = offsets - center[:, None, :]
        cov = np.einsum("bk,bki,bkj->bij", w, centered, centered)
        values, vectors = np.linalg.eigh(cov)
        normal = vectors[:, :, 0]
        dot = np.einsum("bi,bi->b", normal, normals[ids])
        normal *= np.where(dot < 0, -1, 1)[:, None]
        rms = np.sqrt(np.maximum(values[:, 0], 0) / np.maximum(total, 1e-20))
        # A two-dimensional patch needs support in both tangent directions.
        support = (allowed.sum(axis=1) >= 7) & (values[:, 1] > .035 * total)
        support &= (np.abs(dot) > .94) & (rms < .19)
        displacement = np.einsum("bi,bi->b", center, normal)
        strength = .85 * np.clip((.19 - rms) / .08, 0, 1)
        if seam_dist is not None:
            strength *= np.clip((seam_dist[ids] - .025) / .23, 0, 1)
        shift = np.clip(displacement * strength, -limit, limit)
        delta[ids[support]] = normal[support] * shift[support, None]
        local_vertices += int(support.sum())

    # Reject changes that invert, collapse or excessively stretch any triangle.
    # Scaling the shared welded vertices keeps duplicate UV seams consistent.
    def bad_faces(d):
        nv = v + d
        aa, bb, cc = nv[f[:, 0]], nv[f[:, 1]], nv[f[:, 2]]
        nc = np.cross(bb - aa, cc - aa)
        new_area = np.linalg.norm(nc, axis=1)
        projection = np.einsum("ij,ij->i", nc, cross)
        bad = valid & ((projection < .35 * double_area ** 2) |
                       (new_area > 2.0 * double_area))
        for old, new in ((b-a, bb-aa), (c-b, cc-bb), (a-c, aa-cc)):
            old2 = np.einsum("ij,ij->i", old, old)
            new2 = np.einsum("ij,ij->i", new, new)
            bad |= valid & ((new2 > old2 * 2.56) | (new2 < old2 * .20))
        return bad

    for _ in range(8):
        bad = bad_faces(delta)
        if not np.any(bad):
            break
        delta[np.unique(f[bad])] *= .5
    bad = bad_faces(delta)
    # Freezing one triangle can affect its neighbors, so repeat until stable.
    for _ in range(12):
        if not np.any(bad):
            break
        delta[np.unique(f[bad])] = 0
        bad = bad_faces(delta)
    if np.any(bad):
        delta[:] = 0
    shifts = np.linalg.norm(delta, axis=1)
    # Apply the same displacement to the original coordinates, retaining each
    # original UV-split vertex and any sub-tolerance position differences.
    result = (vertices.astype(np.float64) + delta[inverse]).astype(np.float32)
    changed = shifts > .001
    return result, {
        "input_vertices": len(vertices), "welded_vertices": n,
        "triangles": len(f), "degenerate_triangles": int((~valid).sum()),
        "fixed_boundary_vertices": len(boundary), "planar_patches": accepted,
        "wall_axis_confidence": round(float(confidence), 4),
        "axis_aligned_patches": aligned, "eligible_vertices": int(used.sum()),
        "locally_relaxed_candidates": local_vertices,
        "moved_vertices": int(changed.sum()), "max_shift_m": round(float(shifts.max()), 5),
        "moved_shift_percentiles_m_50_90_99": percentile(shifts[changed], [50, 90, 99]),
        "remaining_invalid_faces": int(bad.sum()), "shift_limit_m": limit
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--input", type=Path, default=Path("Build/inputs/UnionSquare/mesh.npz"))
    parser.add_argument("--output", type=Path, default=Path("Build/inputs/UnionSquare/clean.npy"))
    parser.add_argument("--stats", type=Path, default=Path("Build/UnionSquare/clean-stats.json"))
    parser.add_argument("--limit", type=float, default=.5)
    args = parser.parse_args()
    if not 0 < args.limit <= .5:
        parser.error("shift limit must be in (0, 0.5] metres")
    start = time.monotonic()
    with np.load(args.input, allow_pickle=False) as data:
        vertices, faces = data["vertices"], data["faces"]
    if (vertices.ndim != 2 or vertices.shape[1] != 3 or faces.ndim != 2 or
        faces.shape[1] != 3 or not np.isfinite(vertices).all() or
        not len(vertices) or not len(faces) or faces.min() < 0 or faces.max() >= len(vertices)):
        raise ValueError("Invalid mesh")
    result, stats = clean(vertices, faces.astype(np.int64), args.limit)
    stats["seconds"] = round(time.monotonic() - start, 2)
    np.save(args.output, result)
    args.stats.write_text(json.dumps(stats, indent=2) + "\n")
    print(json.dumps(stats, indent=2), flush=True)


if __name__ == "__main__":
    main()
