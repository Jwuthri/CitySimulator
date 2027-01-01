"""Generate a district-balanced, source-bounded proof route for newly measured walls.

The eye stays at the source camera. Pinhole views are rotations of the calibrated
sensor, and every output corner must be inside that sensor. No pixels are filled.
Use --freeze to reuse an earlier route and its exact reference images.
"""
import argparse
import hashlib
import json
import math
import os
import shutil
from collections import Counter, defaultdict
from pathlib import Path

import cv2
import numpy as np

from draw import digest, save
from paris_luna import B, jsonlines
from paris_compile import PACKAGE, inventory
from paris_inventory import load_obstacles
from paris_photo_perspective import project_to_sensor
from project import basis, pinhole, project


def photo_keys(folder):
    return {r['key'] for r in jsonlines(folder/PACKAGE) if r.get('basis') == 'photo'}


def corners_ok(eye, aim, fov, src, mat):
    # A perspective frustum projects to a convex quadrilateral on the sensor.
    # Checking all four corners and positive depth therefore bounds all pixels.
    if src.get('projection') != 'pinhole':
        return True
    half = math.tan(math.radians(fov)/2)
    rays = np.array([[x*half*1.5, y*half, 1] for x in (-1, 1) for y in (-1, 1)]) @ basis(aim-eye)
    depth = (rays @ mat.T)[:, 2]
    x, y = project_to_sensor(rays, mat, src['focal'])
    return bool(np.all(depth > .05) and np.all((x >= 8) & (x <= 2039) & (y >= 8) & (y <= 1071)))


def in_view(points, eye, aim, fov):
    v = (points-eye) @ basis(aim-eye).T
    half = math.tan(math.radians(fov)/2)
    return (v[:, 2] > .1) & (abs(v[:, 0]) < .94*1.5*half*v[:, 2]) & (abs(v[:, 1]) < .94*half*v[:, 2])


def make_poses(s, info):
    src = info['source']
    mat = np.asarray(info['matrix'])
    if src.get('projection') == 'pinhole' and not src.get('focal'):
        return None
    eye = np.r_[src['gps'], src['height']]
    a, b, n = (np.asarray(s[k]) for k in ('left', 'right', 'normal'))
    mid = (a+b)/2
    delta = eye[:2]-mid
    dist = np.linalg.norm(delta)
    if not 3.5 <= dist <= 38 or np.dot(delta, n) < .48*dist:
        return None
    axis = (b-a)/s['width']
    # The front frame aims at the wall, while the street frame looks along it.
    # Both use the actual source position, so obliquity is preserved.
    poses = []
    for style in ('front', 'street'):
        direction = 1 if np.dot(delta, axis) >= 0 else -1
        found = None
        for z in (min(s['h']*.45, 8), min(s['h']*.34, 6), 3.8, 2.8):
            shift = 0 if style == 'front' else direction*min(dist*.19, s['width']*.20)
            aim = np.r_[mid+axis*shift, z]
            for fov in (55., 50., 45., 40., 35., 30.):
                if not corners_ok(eye, aim, fov, src, mat):
                    continue
                sample = np.array([[*(a+t*(b-a)), h] for t in (.18, .5, .82)
                                   for h in (1., min(s['h']*.70, 10))])
                vis = in_view(sample, eye, aim, fov)
                # The middle of the façade and at least four of six samples
                # must be visible in both frames.
                if vis.sum() >= 4 and vis[2] and vis[3]:
                    found = (aim, fov)
                    break
            if found:
                break
        if found is None:
            return None
        poses.append((style, *found))
    return eye, poses


def clear_sight(s, eye, obstacles):
    import shapely as shp
    a, b, n = (np.asarray(s[k]) for k in ('left', 'right', 'normal'))
    origins = a+np.linspace(.15, .85, 7)[:, None]*(b-a)+n*.08
    ends = np.repeat(eye[None, :2], len(origins), axis=0)
    rays = shp.linestrings(np.stack((origins, ends), axis=1))
    return len(obstacles.query(rays, predicate='intersects')[0]) == 0


def source_quality(s, info, proposed):
    """Rank by geometry and recorded photo quality before the blind tie break."""
    eye, views = proposed
    mid = (np.asarray(s['left'])+s['right'])/2
    delta = eye[:2]-mid
    dist = np.linalg.norm(delta)
    incidence = np.dot(delta, s['normal'])/dist
    fit = info.get('fit', {})
    green = fit.get('vegetation', fit.get('wall_green', 0))
    residual = fit.get('median', 5)
    narrow = max(0, 45-min(v[2] for v in views))/15
    # Quantization keeps minor differences from dominating the stable sample.
    return round(3*(1-incidence) + .18*residual + 3*green + .015*dist + .22*narrow, 1)


def links(folder, path):
    for name in (PACKAGE, 'package', 'coverage.json', 'sign-conflicts.json', 'ParisBuildings.sqlite', 'finder.html'):
        src = folder/name
        if src.exists():
            (path/name).symlink_to(os.path.relpath(src, path))


def freeze(folder, path, old):
    poses = json.loads((old/'poses.json').read_text())
    manifest = json.loads((old/'growth-manifest.json').read_text())
    if digest(old/'poses.json') != manifest['poses_sha256']:
        raise ValueError('Frozen poses changed')
    allowed = photo_keys(folder)
    for p in poses:
        if p['site'] not in allowed:
            raise ValueError('Frozen site is no longer photo-based: '+p['site'])
        name = 'photo-'+p['key']+'.jpg'
        if digest(old/name) != manifest['images'][name]:
            raise ValueError('Frozen image changed: '+name)
        shutil.copyfile(old/name, path/name)
    shutil.copyfile(old/'poses.json', path/'poses.json')
    shutil.copyfile(old/'growth-manifest.json', path/'growth-manifest.json')
    return len(poses)


def make(folder, out, baseline, old=None):
    path = out
    path.mkdir(parents=True, exist_ok=False)
    links(folder, path)
    if old:
        print('Frozen views:', freeze(folder, path, old))
        return
    prior = {r['key'] for r in jsonlines(baseline/PACKAGE) if r.get('basis')=='inferred'}
    new = photo_keys(folder) & prior
    for route in (folder,folder/'shops'):
        if (route/'poses.json').is_file():
            new.difference_update(p['site'] for p in json.loads((route/'poses.json').read_text()))
    images = {r['key']: r for r in jsonlines(B/'photos.jsonl')
              if r['key'] in new and r.get('status') == 'ok' and 'matrix' in r and 'source' in r
              and r.get('plan')!='hd_recovery'}
    choices = defaultdict(list)
    for s in inventory():
        k = s['key']
        if k not in images:
            continue
        info = images[k]
        proposed = make_poses(s, info)
        if proposed is None:
            continue
        # Stable district sampling after geometry screening, independent of
        # model text, the game render and manual visual preferences.
        order = hashlib.sha256(('Paris growth proof / '+k).encode()).hexdigest()
        choices[s['arr']].append(((source_quality(s, info, proposed), order), s, info, proposed))
    obstacles = load_obstacles()
    poses, hashes, counts = [], {}, Counter()
    for arr, candidates in sorted(choices.items()):
        for _, s, info, (eye, views) in sorted(candidates, key=lambda x: x[0]):
            if not clear_sight(s, eye, obstacles):
                continue
            src = info['source']
            photo = B/src['path']
            if not photo.is_file() or digest(photo) != src.get('sha256'):
                continue
            im = cv2.imread(str(photo), cv2.IMREAD_COLOR | cv2.IMREAD_IGNORE_ORIENTATION)
            if im is None:
                continue
            mat = np.asarray(info['matrix'])
            if src.get('projection') == 'pinhole' and im.shape[:2] != (1080, 2048):
                continue
            if src.get('projection') != 'pinhole' and im.shape[1] != 2*im.shape[0]:
                continue
            for style, aim, fov in views:
                label = f'arr{arr:02}-{style}'
                rays = pinhole(1440, 960, fov) @ basis(aim-eye)
                if src.get('projection') == 'pinhole':
                    x, y = project_to_sensor(rays, mat, src['focal'])
                    view = cv2.remap(im, x, y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
                else:
                    view = project(im, mat, rays)
                name = 'photo-'+label+'.jpg'
                if not cv2.imwrite(str(path/name), view, [cv2.IMWRITE_JPEG_QUALITY, 95]):
                    raise IOError(name)
                hashes[name] = digest(path/name)
                poses.append(dict(key=label, site=s['key'], arr=arr, street=s.get('street',''),
                                  point=s['location'], eye=eye, aim=aim, fov=fov, source=src,
                                  source_map=s['source_map'], width=s['width'], pool=len(candidates)))
            counts[src.get('projection', 'sphere')] += 1
            break
    save(path/'poses.json', poses)
    present = {r['arr'] for r in poses}
    gaps = sorted(set(range(1, 21))-present)
    save(path/'growth-manifest.json', dict(images=hashes, poses_sha256=digest(path/'poses.json'), new_photo_walls=len(new),
         source_records=len(images), geometry_eligible=sum(map(len, choices.values())),
         districts=sorted(present), gaps=gaps, source_cohorts=dict(counts)))
    print('Growth frames', len(poses), 'districts', len(present), 'gaps', gaps, 'cohorts', dict(counts))


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('folder', type=Path, help='New compiled package folder')
    p.add_argument('--baseline', type=Path, default=Path('Build/StreetVisionParis/release'))
    p.add_argument('--out', type=Path, help='Defaults to <folder>/growth')
    p.add_argument('--freeze', type=Path, help='Previously generated growth route')
    args = p.parse_args()
    folder = args.folder.resolve()
    make(folder, (args.out or folder/'growth').resolve(), args.baseline.resolve(),
         args.freeze.resolve() if args.freeze else None)
