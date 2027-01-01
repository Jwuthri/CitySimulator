"""Compile coarse finish statistics, without putting photographs into the game."""
import cv2
import numpy as np

from paris_luna import B


def panel_palette(key,eave):
    # 6 x 6 low-frequency reflectance samples from the wall plane. They
    # colour the specular film, never a sticker on top of windows or signs.
    path=B/('retail' if (B/'retail.jsonl').exists() else 'walls')/(key+'.jpg')
    image=cv2.imread(str(path),cv2.IMREAD_COLOR|cv2.IMREAD_IGNORE_ORIENTATION)
    if image is None:
        raise ValueError(key)
    h,w=image.shape[:2]
    cut=max(1,round(w*.018))
    top=max(0,round((25-eave)*h/24.92))
    wall=image[top:,cut:-cut][::-1,:,::-1]
    samples=cv2.resize(wall,(36,36),interpolation=cv2.INTER_AREA)
    palette=np.median(samples.reshape(6,6,6,6,3),axis=(1,3))
    # Bound the influence of baked sun, parked vehicles and canopy occlusion.
    gain=np.clip(138/max(1,np.median(palette)),.79,1.42)
    palette=np.clip(palette*gain,44,228).astype(np.uint32)
    return (palette[:,:,0]*65536+palette[:,:,1]*256+palette[:,:,2]).flatten().tolist()


def materials(site,attr,ob,stats):
    if not ob:
        return
    skin=ob['skin']
    if site.get('skin') in ('glass','ribbon'):
        if skin==site['skin']:
            site['film']=panel_palette(site['key'],site['eave'])
            stats['sampled_glazing']+=1
    elif skin=='brick' and (site['masonry']=='brick' or attr.get('wall_material') in (None,'','brick')):
        if site['masonry']!='brick':
            rgb=site['tint']
            site.update(wall='brown brick' if rgb[0]<158 else 'red brick',masonry='brick',
                        tint=[int(x*.34+y*.66) for x,y in zip(rgb,(170,102,78))],joints='all')
        stats['surveyed_brick']+=1
    elif skin=='blank' and site['basis']=='inferred' and site.get('skin')!='modern':
        # Suppress borrowed rows of windows on blind party walls. Keep
        # the common envelope, eave, roof and any observed shops below.
        site.update(skin='blank',dormers='none',pilasters=False,cornice='plain',ornament='minimal')
        stats['blind_wall']+=1
