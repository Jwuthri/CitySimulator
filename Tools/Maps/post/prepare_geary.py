"""Rectify the six local Geary Street survey panoramas.

Usage: python -B Tools/Maps/post/prepare_geary.py OUTPUT.npz MANIFEST...
Manifests are ordered stone, east glass, central glass, west glass,
historic shops, and corner. All inputs are local survey files.
"""
import argparse
from pathlib import Path
import sys

import numpy as np
from scipy.ndimage import binary_dilation, distance_transform_edt, map_coordinates

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from post.survey import panorama, camera, wall


# The four ties are top left, top right, bottom left, bottom right in
# the common 300 px focal-length gnomonic view. Each plane runs from
# east to west in the view from Union Square.
CALIBRATION = [
    ('stone', (1100, 1200), [(296,660),(1575,483),(343,2040),(1535,2005)]),
    ('glass_e', (560, 920), [(810,1060),(1230,1125),(805,2040),(1205,2040)]),
    ('glass_c', (448, 920), [(620,1240),(998,1240),(640,2040),(977,2040)]),
    ('glass_w', (660, 920), [(395,1120),(1050,1120),(415,2040),(1030,2040)]),
    ('historic', (620, 700), [(560,1380),(1020,1590),(560,2040),(1010,2030)]),
    ('corner', (760, 860), [(595,1055),(1170,1125),(595,2055),(1150,2055)]),
]


def repair_missing(pixels, key):
    """Replace missing panorama tiles with adjacent matching facade courses."""
    missing = binary_dilation(pixels.max(axis=2) < 5, iterations=1)
    if not missing.any():
        return pixels
    h, w = missing.shape
    v, u = np.mgrid[:h, :w]
    # Repeated stone window bays are a better fit than stretched edge pixels.
    # Search both directions and select the nearest intact equivalent bay.
    if key == 'stone':
        stride = round(w * .68 / 7)
        result = pixels.copy()
        original_missing = missing.copy()
        # The parapet is plain stone around the sign.
        plain = missing & (v < 145)
        result[plain] = pixels[v[plain] + 180, 995 + (u[plain] % 65)]
        missing[plain] = False
        for shift in sorted(range(-9,10), key=abs):
            if shift == 0:
                continue
            uu = u + shift * stride
            valid = missing & (uu >= 0) & (uu < w)
            clipped = np.clip(uu,0,w-1)
            valid &= ~original_missing[v,clipped]
            result[valid] = pixels[v[valid],clipped[valid]]
            missing[valid] = False
        pixels = result
    if missing.any():
        nearest = distance_transform_edt(missing, return_distances=False, return_indices=True)
        pixels[missing] = pixels[tuple(nearest[:,missing])]
    return pixels


def replace(dst, rect, src, source_rect, feather=3):
    """Copy a matching piece of the same elevation into an occlusion."""
    l,t,r,b = rect
    a,c,e,f = source_rect
    y,x = np.mgrid[:b-t,:r-l]
    sx = a + (x+.5)*(e-a)/(r-l)-.5
    sy = c + (y+.5)*(f-c)/(b-t)-.5
    patch = np.stack([map_coordinates(src[:,:,k], (sy,sx), order=1,
                                      mode='nearest') for k in range(3)], axis=-1)
    edge = np.minimum.reduce((x+1, r-l-x, y+1, b-t-y))
    alpha = np.minimum(edge / max(feather,1), 1)[...,None]
    dst[t:b,l:r] = np.clip(dst[t:b,l:r]*(1-alpha)+patch*alpha,0,255)


def clean(textures, entrance=None):
    s = textures['stone']
    original = s.copy()
    replace(s,(396,942,431,1190),s,(501,942,536,1190))
    # Rebuild the ground-floor stone behind the trees from an uninterrupted
    # area of the same limestone. Restore individual display windows below.
    yy,xx = np.mgrid[:160,:1100]
    tx = 961 + 116 - abs((xx % 232)-116)
    ty = 746 + 145 - abs((yy % 290)-145)
    patch = original[ty,tx]
    alpha = np.minimum((yy+1)/12,1)[...,None]
    s[1040:1200] = (s[1040:1200]*(1-alpha)+patch*alpha).astype('u1')
    for rect, donor in (
        ((35,1064,204,1199),(448,1069,621,1199)),
        ((241,1138,319,1199),(350,1140,402,1199)),
        ((350,1140,405,1199),(350,1140,405,1199)),
        ((445,1069,622,1199),(445,1069,622,1199)),
        ((655,1137,720,1199),(655,1137,720,1199)),
        ((760,1137,825,1199),(655,1137,720,1199)),
        ((870,1068,1045,1199),(445,1069,622,1199)),
    ):
        replace(s,rect,original,donor,1)
    # The wall lettering is partly obscured by trees in this capture.
    # Keep the clear entrance sign and leave the obscured wall plain.
    replace(s,(36,1125,202,1147),original,(446,1125,470,1147),1)
    replace(s,(871,1125,1044,1147),original,(446,1125,470,1147),1)
    replace(s,(920,1128,990,1145),original,(920,1128,990,1145),1)
    replace(s,(900,1151,995,1197),original,(900,1151,995,1197),2)

    e = textures['glass_e']
    replace(e,(376,584,481,735),e,(222,584,327,735))
    replace(e,(341,759,501,919),e,(64,759,175,919))
    w = textures['glass_w']
    replace(w,(427,585,477,740),w,(272,585,322,740))
    # Lease signs and pedestrians occupy the shop windows in this capture.
    # Use the unobstructed glazing from the neighbouring wing.
    for l,r in ((29,144),(164,260),(277,367),(389,484),(502,622)):
        replace(w,(l,772,r,919),e,(65,768,172,911))
    c = textures['glass_c']
    y,x = np.mgrid[:c.shape[0],:c.shape[1]]
    shift = 80*np.sin(np.pi*(x+.5)/c.shape[1])*(1-y/c.shape[0])
    c = np.stack([map_coordinates(c[:,:,k],(y+shift,x),order=1,
                                   mode='nearest') for k in range(3)],axis=-1)
    textures['glass_c'] = c
    # The canopy is rebuilt in 3D. Tile the adjacent stone pier behind it.
    yy,xx = np.mgrid[:113,:448]
    sx = 5 + 52 - abs((xx % 104)-52)
    sy = 731 + 95 - abs((yy % 190)-95)
    c[650:763] = e[sy,sx]
    replace(c,(0,0,448,16),c,(0,145,448,161),1)
    if entrance is None:
        replace(c,(5,848,443,919),e,(191,777,300,908))
    else:
        # July's entrance capture has clear glass on both sides of the
        # pedestrians. Preserve the photographed door frames and reflections.
        replace(entrance,(159,78,232,157),entrance,(87,78,160,157),1)
        replace(entrance,(232,78,302,157),entrance,(302,78,372,157),1)
        c[763:920] = entrance
        # Reuse different clear areas of the adjacent entrance glazing for
        # the leased shop windows, keeping their stone surrounds intact.
        donors=((20,9,82,124),(86,9,151,124),(306,9,370,124),
                (372,9,439,124),(89,10,150,120))
        for (l,r),donor in zip(((39,135),(174,252),(285,358),
                                (398,474),(511,613)),donors):
            replace(w,(l,786,r,916),entrance,donor,2)
        for (l,r),donor in zip(((72,162),(207,287),(354,481)),donors):
            replace(e,(l,781,r,916),entrance,donor,2)
    h = textures['historic']
    # Extend the clear upper portion of each shop window to its sill.
    # Preserve the vertical window frames and the photographed fascia.
    replace(h,(0,665,620,699),h.copy(),(0,627,620,661),2)
    k = textures['corner']
    replace(k,(523,593,594,856),k,(314,593,385,856))
    replace(k,(260,817,365,859),k,(72,782,177,824))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    parser.add_argument('manifests', nargs=6, type=Path)
    parser.add_argument('--stone-extra', action='append', default=[], type=Path)
    parser.add_argument('--entrance', type=Path)
    args = parser.parse_args()
    textures = {}
    for (key, size, corners), manifest in zip(CALIBRATION, args.manifests):
        sources = [manifest, *args.stone_extra] if key == 'stone' else manifest
        pano = panorama(sources)
        cam = camera(pano, 2048, 300, 800, 2000)
        pixels = wall(cam, *size, corners)
        textures[key] = repair_missing(pixels, key)
        del cam, pano
    entrance = None
    if args.entrance:
        pano = panorama(args.entrance)
        cam = camera(pano,2048,480,640,830)
        entrance = wall(cam,448,157,[(401,684),(976,684),(406,895),(969,895)])
        del cam, pano
    clean(textures, entrance)
    np.savez_compressed(args.output, **textures)


if __name__ == '__main__':
    main()
