"""Rectify local Stockton Street survey panoramas into front elevations.

Pass the local manifests for 240/260, 218, 200, Neiman Marcus and 216,
in that order. All image ties are in a level pinhole
projection with focal length 300, principal point (700, 1600).
"""
import argparse
import sys
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from post.survey import panorama, camera, wall

SPECS = {
    '260': (1480, 576, 864, [(370,1290),(485,1210),(365,1640),(510,1650)]),
    '240': (1480, 800, 1040, [(484.83,1042.75),(809.64,822.09),(505.16,1646.24),(862.06,1643.07)]),
    'brick': (1500, 480, 720, [(480,1210),(914,800),(535,1635),(920,1650)]),
    'podium': (1800, 640, 840, [(365,994),(880,683),(416,1633),(916,1651)]),
    'neiman': (2130, 1120, 800, [(50,660),(1360,895),(80,1665),(1320,1630)]),
    'bape': (2600, 224, 640, [(20,1300),(370,1350),(12,1680),(390,1650)]),
}


def clone(image,polygon,offset,feather=3):
    """Replace a foreground obstruction with a nearby matching facade bay."""
    from PIL import ImageDraw, ImageFilter
    mask=Image.new('L',(image.shape[1],image.shape[0]))
    ImageDraw.Draw(mask).polygon(polygon,fill=255)
    if feather:mask=mask.filter(ImageFilter.GaussianBlur(feather))
    alpha=np.asarray(mask,dtype='f')[...,None]/255
    yy,xx=np.mgrid[:image.shape[0],:image.shape[1]]
    dx,dy=offset
    sample=image[np.clip(yy+dy,0,image.shape[0]-1),np.clip(xx+dx,0,image.shape[1]-1)]
    return np.rint(image*(1-alpha)+sample*alpha).astype('u1')


def clean(name,p):
    h,w=p.shape[:2]
    if name=='260':
        p=clone(p,[(308,582),(342,580),(363,832),(318,836)],(-180,0))
        p=clone(p,[(0,827),(576,827),(576,863),(0,863)],(0,-36),1)
    elif name=='brick':
        p=np.asarray(Image.fromarray(p[:,40:465]).resize((480,720),Image.Resampling.LANCZOS))
    elif name=='240':
        # The streetlamp and its banner cross the lower elevation.
        p=clone(p,[(192,530),(280,548),(302,900),(211,900)],(139,0),2)
        p=clone(p,[(213,898),(261,898),(261,1040),(213,1040)],(144,0),1)
        p=clone(p,[(259,1014),(337,1014),(337,1039),(259,1039)],(0,-31),1)
        p=clone(p,[(0,384),(182,530),(195,608),(171,609),(0,439)],(422,-3),2)
    elif name=='bape':
        p=clone(p,[(170,0),(223,0),(223,413),(185,413)],(-155,0),2)
        p=clone(p,[(85,80),(160,80),(185,258),(95,258)],(-65,0),3)
    elif name=='neiman':
        # Repeat the neighbouring glass bay and granite lozenges over
        # pedestrians, planting and the edge of the survey's missing tile.
        p=clone(p,[(195,735),(265,735),(274,799),(187,799)],(-100,0),3)
        p=clone(p,[(430,733),(491,733),(504,799),(425,799)],(-75,0),2)
        p=clone(p,[(490,732),(559,732),(565,799),(490,799)],(135,0),2)
        p=clone(p,[(862,723),(1017,723),(1040,799),(854,799)],(-220,0),3)
        # Fill the unavailable rightmost survey strip with the same granite.
        p=clone(p,[(1090,440),(1119,440),(1119,799),(1090,799)],(-230,0),1)
    return p


def prepare(manifests):
    # 260 and 240 share the same capture.
    source=dict(zip(('260','240','brick','podium','neiman','bape'),
                    (manifests[0],manifests[0],*manifests[1:])))
    data={}
    for name,(yaw,w,h,corners) in SPECS.items():
        manifest=source[name]
        img=panorama(manifest)
        cam=camera(img,yaw,300,700,1600)
        pixels=wall(cam,w,h,corners)
        if (pixels.max(axis=2)==0).mean()>.03:
            raise ValueError(f'Missing source coverage for {name}')
        if name=='brick':
            # The adjoining 216 entrance is unobstructed in this capture.
            adjacent=wall(cam,224,260,[(920,1458),(1245,1440),(925,1650),(1245,1650)])
        data[name]=clean(name,pixels)
        if name=='bape':
            data[name][380:]=adjacent
        del cam,img
    return data


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('manifests',nargs=5,help='240/260, brick, podium, Neiman, BAPE manifests')
    parser.add_argument('--output',type=Path)
    parser.add_argument('--preview-dir',type=Path)
    args=parser.parse_args()
    data=prepare(args.manifests)
    if args.preview_dir:
        args.preview_dir.mkdir(parents=True,exist_ok=True)
        for name,pixels in data.items():
            Image.fromarray(pixels).save(args.preview_dir/f'stockton-projection-{name}.png')
    if args.output:
        np.savez_compressed(args.output,**data)


if __name__=='__main__':
    main()
