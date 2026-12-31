"""Rectify local Street View tiles for Powell Street.

Usage: python3 Tools/Maps/post/prepare_powell.py manifests.json output.npz
The JSON maps south, first_court, middle, second_court, north to local
manifest paths. Optional first_ground and second_ground provide alternate
views of the two entrances. No network access is used.
"""
import json
from pathlib import Path
import sys

import numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from post.survey import panorama, camera, wall


def prepare(manifests, output_path):
    images = {}

    def project(name):
        return camera(panorama(manifests[name]), 2048, 350, 550, 1750)

    def rect(cam, size, corners):
        return wall(cam, *size, corners)

    cam = project('south')
    images['p0'] = rect(cam, (480, 1536),
        [(455,420),(900,275),(414,1798),(803,1798)])
    del cam
    cam = project('middle')
    images['p2'] = rect(cam, (512, 1536),
        [(315,410),(778,325),(300,1798),(695,1798)])
    # The upper cornice is the same architectural treatment on each wing.
    # Retain it where the north view's upper panorama tiles are unavailable.
    cam = project('north')
    body = rect(cam, (1024, 1245),
        [(90,595),(1060,600),(65,1798),(1030,1798)])
    roof = images['p2'][:292]
    roof = np.concatenate((roof, roof), axis=1)
    roof = np.asarray(Image.fromarray(roof).resize((1024,291), Image.Resampling.LANCZOS))
    images['p4'] = np.concatenate((roof,body),axis=0)
    del cam
    for key,source,upper,ground in (
        ('p1','first_court',
         [(550,1160),(672,1160),(520,1510),(680,1510)],
         [(518,1550),(794,1550),(514,1798),(795,1798)]),
        ('p3','second_court',
         [(557,1120),(655,1110),(530,1530),(680,1530)],
         [(440,1555),(710,1555),(440,1798),(710,1798)]),
    ):
        cam = project(source)
        images[key] = rect(cam, (384, 1344), upper)
        ground_name = 'first_ground' if key=='p1' else 'second_ground'
        if ground_name in manifests:
            cam = project(ground_name)
        images[key+'base'] = rect(cam, (384, 320), ground)
        del cam
    clean(images)
    np.savez_compressed(output_path, **images)


def clean(images):
    """Continue the masonry over sky and remove street-level occlusions."""
    def paste(dst, bounds, src, crop):
        l,t,r,b=bounds
        tile=Image.fromarray(src).crop(crop).resize((r-l,b-t), Image.Resampling.BICUBIC)
        dst[t:b,l:r]=np.asarray(tile)

    for key in ('p0','p2','p4'):
        a=images[key]
        h,w=a.shape[:2]
        if key=='p4':
            for start,end in ((0,512),(512,1024)):
                for y in range(291):
                    a[y,start:start+32]=a[y,start+32]
                    a[y,end-28:end]=a[y,end-29]
        else:
            for y in range(1260):
                left,right=(55,458) if key=='p2' else (45,425)
                if y<220:
                    left,right=35,w-35
                # Mirror a narrow strip of the stone quoins, avoiding both
                # sky and neighbouring walls beyond the elevation.
                for x in range(left):
                    a[y,x]=a[y,left+(left-1-x)%24]
                for x in range(right,w):
                    a[y,x]=a[y,right-1-(x-right)%24]
        if key=='p0':
            a[:]=np.clip((a.astype('f')-115)*1.16+107,0,255).astype('u1')

    # Remove the sky between the eaves and the top edge of the crop.
    # The parapet is solid stone in the model.
    from scipy.ndimage import distance_transform_edt, gaussian_filter
    for key in ('p0','p2'):
        a=images[key]
        a[:18]=a[18:36][::-1]
        rgb=a[:245].astype('i2')
        sky=((rgb[:,:,2]-rgb[:,:,0]>14)&(rgb[:,:,2]>145)&
             (rgb[:,:,2]-rgb[:,:,1]>5))
        sky|=(rgb.min(2)>200)
        if sky.any():
            near=distance_transform_edt(sky,return_distances=False,return_indices=True)
            a[:245][sky]=a[:245][tuple(near[:,sky])]

    # The south view has strong sun flare across the cornice. The same
    # carved course is clear in the central view.
    roof=np.asarray(Image.fromarray(images['p2'][:242,60:450])
                    .resize((480,242),Image.Resampling.LANCZOS))
    images['p0'][:242]=roof
    # Use the repaired cornice for the north wing as well. Crop inside
    # the wall's silhouette so no sky wedges repeat between the wings.
    roof=Image.fromarray(images['p2'][:292,60:450]).resize((512,291),Image.Resampling.LANCZOS)
    roof=np.asarray(roof)
    images['p4'][:291]=np.concatenate((roof,roof[:,::-1]),axis=1)

    def erase(a, mask, donor_left, donor_right):
        # Sample the same course or pane beside an obstruction. Feather only
        # the two-pixel border, keeping the rest of the photograph untouched.
        ys,xs=np.nonzero(mask)
        if not len(xs): return
        x0=int(xs.min())
        span=donor_right-donor_left
        srcx=donor_left+abs((xs-x0)%(2*span)-span)%span
        replacement=a.copy()
        replacement[ys,xs]=a[ys,srcx]
        alpha=gaussian_filter(mask.astype('f'),.65)[...,None]
        a[:]=np.rint(a*(1-alpha)+replacement*alpha).astype('u1')

    def lamp(a,x,top,globe,base,donor):
        from PIL import ImageDraw
        mask=Image.new('L',(a.shape[1],a.shape[0]))
        d=ImageDraw.Draw(mask)
        d.ellipse((x-17,globe-17,x+17,globe+17),fill=1)
        d.rectangle((x-4,top,x+4,base),fill=1)
        erase(a,np.asarray(mask,dtype=bool),*donor)

    # Street lamps lie over the piers and some display glass. Keep the
    # original, unobstructed portion of each shop's own window.
    for key,lamps in (
        ('p0',[(140,1365,1417,1535,(99,122)),(369,1360,1417,1535,(325,348))]),
        ('p2',[(48,1365,1418,1535,(161,187)),(291,1365,1418,1535,(301,317))]),
        ('p4',[(120,1350,1410,1535,(70,95)),(365,1350,1410,1535,(313,338)),
                (550,1350,1410,1535,(570,595)),(740,1350,1410,1535,(753,772)),
                (930,1350,1410,1535,(953,980))]),
    ):
        a=images[key]
        for x,top,globe,base,donor in lamps:
            lamp(a,x,top,globe,base,donor)

    # Remove people and vehicles at the threshold in small, local patches.
    # Plinth stone comes from a clear section at the same height.
    for key,areas in (
        ('p0',[(0,1490,35,1536),(205,1489,278,1536),(280,1481,355,1536),
               (425,1490,480,1536)]),
        ('p2',[(0,1504,57,1536),(71,1517,116,1536),(408,1510,512,1536)]),
        ('p4',[(69,1502,113,1536),(466,1487,515,1536),(779,1490,888,1536)]),
    ):
        a=images[key]
        from PIL import ImageDraw
        for l,t,r,b in areas:
            mask=Image.new('L',(a.shape[1],a.shape[0]))
            ImageDraw.Draw(mask).rectangle((l,t,r-1,b-1),fill=1)
            if key=='p0' and l in (205,280) or key=='p4' and l==779:
                # Continue each affected display or door from its own
                # unobstructed upper glass, keeping the vertical frames.
                original=a.copy()
                for y in range(t,b):
                    sy=t-1-(y-t)%max(1,min(19,t-1420))
                    a[y,l:r]=original[sy,l:r]
            else:
                donor={'p0':(160,180),'p2':(161,187),'p4':(420,448)}[key]
                erase(a,np.asarray(mask,dtype=bool),*donor)
        # Remove the narrow slivers of sky beyond the street wall's ends.
        a[:,-6:]=a[:,-18:-12][:,::-1]
        a[:,:6]=a[:,12:18][:,::-1]

    for key in ('p1','p3'):
        a=images[key]
        # Flags occupy the lower court view. Reuse the unobstructed
        # masonry and sash courses from the same court above.
        original=a.copy()
        for y in range(840,len(a)):
            sy=420+(y-840)%420
            t=min(1,(y-840)/35)
            a[y]=np.rint(original[y]*(1-t)+original[sy]*t).astype('u1')
        if key=='p1':
            a[:]=np.clip((a.astype('f')-110)*1.16+101,0,255).astype('u1')

    a=images['p3base']
    original=a.copy()
    paste(a,(40,111,105,305),original,(260,111,333,305))
    paste(a,(230,100,257,305),original,(113,100,137,305))
    paste(a,(0,303,384,320),original,(0,294,384,300))
    door=a.copy()
    a=images['p1base']
    original=a.copy()
    paste(a,(0,276,105,320),original,(38,125,88,185))
    paste(a,(297,276,384,320),original,(40,125,90,185))
    paste(a,(125,270,291,320),door,(150,245,217,300))


if __name__ == '__main__':
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    config = Path(sys.argv[1])
    paths = {k: config.parent / v for k,v in json.loads(config.read_text()).items()}
    prepare(paths, sys.argv[2])
