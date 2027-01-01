"""Offline lower-floor proposal planner for tall inferred Paris street walls.

No downloads or inference. Pinhole proposals are bounded against the nominal
sensor; cached pinholes are additionally calibrated before selection. Uncached
sources require the same calibrated checks in the photo worker before publication.
"""
import argparse
import collections
import json
import math
import os
from pathlib import Path

import cv2
import numpy as np
import pyarrow.parquet as pq
import shapely as shp
from scipy.spatial import cKDTree

from paris_photo_index import DIR, HOST
from paris_photo_match import compact, gps, inventories
from paris_photo_planar import FOCAL
from paris_photo_perspective import basis, camera, project_to_sensor
from paris_pinhole_pairs import interval
from paris_inventory import load_obstacles

HEIGHTS = (25., 22., 19., 16., 13., 10., 9.)
cv2.setNumThreads(2)


def rows(path):
    with path.open() as f:
        for line in f:
            if line.strip():
                yield json.loads(line)


def nominal_extent(site, eye, mat):
    for height in HEIGHTS:
        iv = interval(site, eye, mat, FOCAL, height, 45)
        if iv and iv[0] <= 1e-6 and iv[1] >= 1-1e-6:
            return height
    return 0.


def plan(release, out):
    out.mkdir(parents=True, exist_ok=True)
    target = {r['key'] for r in rows(release/'ParisStreetVision.jsonl') if r.get('basis') == 'inferred'}
    sites = [s for s in inventories(True) if s['key'] in target and s['h'] > 35 and s['width'] <= 50]
    attempted = collections.defaultdict(set)
    keys = {s['key'] for s in sites}
    for r in rows(DIR/'photos.jsonl'):
        if r['key'] in keys:
            attempted[r['key']].update(v for v in (r.get('sid'), r.get('primary_sid')) if v)
            attempted[r['key']].update(v[0] for v in r.get('alternate_attempts', []) if v)
    catalogs = []
    for filename, projection in (('cameras.parquet', 'sphere'), ('pinhole.parquet', 'pinhole')):
        table = pq.read_table(DIR/filename)
        src = table.to_pylist()
        pos = gps(table)
        with os.scandir(DIR/('rect' if projection == 'pinhole' else 'sd')) as it:
            cache = {e.name[:-4] for e in it if e.name.endswith('.jpg') and e.is_file()}
        valid = [i for i, v in enumerate(src) if v['licence'] == 'etalab-2.0'
                 and v['url'].startswith(HOST+'derivates/') and v['url'].endswith('/sd.jpg')]
        src = [src[i] for i in valid]
        pos = pos[valid]
        mats = None
        if projection == 'pinhole':
            theta = np.deg2rad(np.array([v['az'] for v in src]))
            phi = np.deg2rad(-1.)
            zeros = np.zeros(len(theta))
            right = np.stack((np.cos(theta), -np.sin(theta), zeros), axis=1)
            ahead = np.stack((np.sin(theta), np.cos(theta), zeros), axis=1)
            forward = ahead*np.cos(phi)
            forward[:, 2] = np.sin(phi)
            up = np.cross(right, forward)
            mats = np.stack((right, up, forward), axis=1)
        catalogs.append((projection, src, pos, cKDTree(pos), cache, mats))
    obstacles = load_obstacles()
    options = collections.defaultdict(list)
    stats = collections.Counter(target=len(sites))
    for projection, srcs, positions, tree, cached, mats in catalogs:
        candidate_walls = set()
        for i, s in enumerate(sites):
            a, b, normal = (np.asarray(s[k]) for k in ('left', 'right', 'normal'))
            mid = (a+b)/2
            width = s['width']
            j = np.asarray(tree.query_ball_point(mid, 55 if projection == 'sphere' else 72), dtype=int)
            if not len(j):
                continue
            delta = positions[j]-mid
            dist = np.linalg.norm(delta, axis=1)
            back = delta @ normal
            cosine = back/np.maximum(.1, dist)
            left, right = a-positions[j], b-positions[j]
            ld, rd = np.linalg.norm(left, axis=1), np.linalg.norm(right, axis=1)
            angle = np.arccos(np.clip(np.sum(left*right,axis=1)/np.maximum(.01,ld*rd), -1, 1))
            pixels = angle*2048/(2*math.pi)
            good = (back >= 3.5) & (cosine >= (.42 if projection == 'sphere' else .25))
            if projection == 'sphere':
                u = np.asarray(s['u'])
                deviation = abs((positions[j]-s['road']) @ (u[::-1]*[1,-1]))
                good &= ((pixels >= 76) & (pixels/width >= 5.6) & (np.maximum(ld,rd) < 5*back)
                         & (deviation <= np.clip(.5*back+3.5, 5.5, 15)))
                extent = np.full(len(j), 25.)
            else:
                # Project all four wall corners for every proposed height.
                # A conservative sensor border is retained before calibration.
                corners = np.empty((len(j), len(HEIGHTS)+1, 2, 3))
                corners[:, :, 0, :2] = left[:,None,:]
                corners[:, :, 1, :2] = right[:,None,:]
                corners[:, 0, :, 2] = -2.42
                corners[:, 1:, :, 2] = np.asarray(HEIGHTS)[None,:,None]-2.5
                xyz = np.einsum('nhpc,nkc->nhpk', corners, mats[j])
                x, y, z = np.moveaxis(xyz, -1, 0)
                inside = ((z > 1) & (abs(x*FOCAL) <= 978.5*z) & (abs(y*FOCAL) <= 494.5*z))
                base = inside[:,0,:].all(1)
                levels = inside[:,1:,:].all(2) & base[:,None]
                extent = np.max(np.where(levels, np.asarray(HEIGHTS)[None,:], 0),axis=1)
                x1 = 1023.5 + FOCAL*x[:,0,0]/np.maximum(.01,z[:,0,0])
                x2 = 1023.5 + FOCAL*x[:,0,1]/np.maximum(.01,z[:,0,1])
                pixels = x2-x1
                good &= (extent >= 9) & (pixels >= 76) & (pixels/width >= 5.6)
            j, cosine, pixels, dist, extent = (v[good] for v in (j, cosine, pixels, dist, extent))
            if not len(j):
                continue
            fresh = np.array([srcs[k]['id'] not in attempted.get(s['key'], ()) for k in j], bool)
            j, cosine, pixels, dist, extent = (v[fresh] for v in (j, cosine, pixels, dist, extent))
            if not len(j):
                continue
            cache = np.array([srcs[k]['id'] in cached for k in j])
            car = np.array([srcs[k]['author'] == 'immergis' for k in j])
            cost = (2.2*(1-cosine) + 85/pixels + 12/(pixels/width) + .012*dist
                    + .16*(25-extent) - .20*cache + .25*(~car))
            order = np.lexsort((j, cost))[:32]
            for k in order:
                options[i].append((float(cost[k]), projection, int(j[k]), float(extent[k])))
                candidate_walls.add(i)
        stats[projection+'_candidate_walls'] = len(candidate_walls)
    stats['any_candidate_walls'] = len(options)
    selected = []
    for i, choices in sorted(options.items()):
        s = sites[i]
        a, b, normal = (np.asarray(s[k]) for k in ('left', 'right', 'normal'))
        origins = a+np.linspace(.015,.985,13)[:,None]*(b-a)+normal*.08
        for cost, projection, j, extent in sorted(choices)[:32]:
            _, srcs, pos, _, cached, mats = catalogs[projection == 'pinhole']
            src = srcs[j]
            rays = shp.linestrings(np.stack((origins, np.repeat(pos[j][None,:], len(origins), axis=0)),axis=1))
            if len(obstacles.query(rays, predicate='intersects')[0]):
                continue
            calibrated = False
            if projection == 'pinhole' and src['id'] in cached:
                im = cv2.imread(str(DIR/'rect'/(src['id']+'.jpg')), cv2.IMREAD_COLOR|cv2.IMREAD_IGNORE_ORIENTATION)
                if im is None or im.shape[:2] != (1080,2048):
                    continue
                info = dict(src, gps=pos[j].tolist(), height=2.5)
                try:
                    mat, focal, fit = camera(im, info, s)
                except (ValueError, ArithmeticError, np.linalg.LinAlgError, cv2.error):
                    continue
                if fit['inliers'] < 35 or fit['median'] > 3.7:
                    continue
                eye = np.r_[pos[j], 2.5]
                extent = 0.
                for h in HEIGHTS:
                    iv = interval(s, eye, mat, focal, h, 8)
                    if iv and iv[0] <= 1e-6 and iv[1] >= 1-1e-6:
                        extent = h
                        break
                if extent < 9:
                    continue
                calibrated = True
            site = dict(s, lower_only=True, estimate=extent, score=round(cost,4),
                        first=s['rank']==1, plan='extra_tall',
                        calibrated_preflight=calibrated, clear_rays=13)
            selected.append((projection, j, site))
            stats[projection+'_selected'] += 1
            if projection == 'pinhole':
                stats['pinhole_calibrated_preflight' if calibrated else 'pinhole_pending_calibration'] += 1
            stats['cached_selected'] += src['id'] in cached
            stats['extent_'+str(int(extent))] += 1
            break
    groups = collections.defaultdict(list)
    for projection, j, site in selected:
        groups[projection,j].append(site)
    # Give each district an early opportunity, then order by expected quality.
    districts = collections.defaultdict(list)
    for (projection,j), group in groups.items():
        s = min(group, key=lambda x: x['score'])
        districts[s['arr']].append((s['score'], projection, j))
    sequence = []
    for arr, group in sorted(districts.items()):
        for n, (score, projection, j) in enumerate(sorted(group)):
            sequence.append((n,score,projection,j))
    sequence.sort()
    tmp = out/'schedule.part'
    with tmp.open('w') as f:
        for _, _, projection, j in sequence:
            _, srcs, pos, _, _, _ = catalogs[projection == 'pinhole']
            src = dict(srcs[j])
            src['date'] = src['date'].isoformat()+'Z'
            src.update(gps=pos[j].tolist(), path=('rect/' if projection=='pinhole' else 'sd/')+src['id']+'.jpg',
                       height=2.5 if src['author']=='immergis' else 1.9)
            if projection == 'pinhole':
                src.update(projection='pinhole', fov=95)
            f.write(compact({'source':src,'sites':groups[projection,j]})+'\n')
    tmp.replace(out/'schedule.jsonl')
    stats['selected'] = len(selected)
    stats['cameras'] = len(groups)
    (out/'summary.json').write_text(json.dumps(dict(stats), indent=2)+'\n')
    print(json.dumps(dict(stats), indent=2), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--release', type=Path, default=Path('Build/StreetVisionParis/release'))
    p.add_argument('--out', type=Path, default=DIR/'extra_tall')
    args = p.parse_args()
    plan(args.release, args.out)
