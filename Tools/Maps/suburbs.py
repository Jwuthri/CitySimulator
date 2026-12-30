"""Rasterize the offline regional atlas. OSM via OpenFreeMap, same projection as 5.city."""
from regions import config, requests, out, Path
from PIL import Image, ImageDraw
from concurrent.futures import ThreadPoolExecutor
import json, time, math, mapbox_vector_tile

import os
world=int(os.environ.get('TIDEHAVEN_ATLAS','5'))
cache=Path("Build/ParisImport/terrain" if world==5 else "Build/inputs/World/terrain")
cache.mkdir(exist_ok=True,parents=True)
meta=cache/'planet.json'
if not meta.exists():
    r=requests.get('https://tiles.openfreemap.org/planet',timeout=30)
    r.raise_for_status()
    meta.write_bytes(r.content)
url=json.loads(meta.read_text())['tiles'][0]
unit,cx,cy,_=config(world)

def fetch(tile):
    z,x,y=tile
    dest=cache/f"{z}-{x}-{y}.pbf"
    if not dest.exists():
        for i in range(4):
            try:
                response=requests.get(url.format(z=z,x=x,y=y),timeout=32,headers={'User-Agent':'Tidehaven / local offline city atlas'})
                response.raise_for_status()
                dest.write_bytes(response.content)
                break
            except Exception:
                if i==3:raise
                time.sleep(i+1)
    return dest

def terrain(z,extent,pixels):
    step=unit*2**(14-z)
    sx,sy=cx/2**(14-z),cy/2**(14-z)
    radius=extent/step/2
    tiles=[(z,x,y) for x in range(math.floor(sx-radius),math.ceil(sx+radius)) for y in range(math.floor(sy-radius),math.ceil(sy+radius))]
    print(z,len(tiles),flush=True)
    scale=pixels/extent
    result=Image.new('RGB',(pixels,pixels),'#142932')
    colors={'wood':'#10352e','grass':'#17392f','park':'#14362f','residential':'#243843','industrial':'#293c46',
            'railway':'#2b3f4b','commercial':'#2c404d','retail':'#2c404d','cemetery':'#1a3931','city':'#2b3d4b'}
    with ThreadPoolExecutor(max_workers=4) as pool:
        for (_,x,y),file in zip(tiles,pool.map(fetch,tiles)):
            tile=mapbox_vector_tile.decode(file.read_bytes(),default_options={'y_coord_down':True})
            ox,oy=round(pixels/2+(x-sx)*step*scale),round(pixels/2+(y-sy)*step*scale)
            w=round(pixels/2+(x+1-sx)*step*scale)-ox
            h=round(pixels/2+(y+1-sy)*step*scale)-oy
            canvas=Image.new('RGB',(w,h),'#142932')
            draw=ImageDraw.Draw(canvas)
            for layer in ['landuse','landcover','park','water','waterway','transportation']:
                if layer not in tile:continue
                ratio=w/tile[layer]['extent']
                def xy(line):return [(round(p[0]*ratio),round(p[1]*ratio)) for p in line]
                for f in tile[layer]['features']:
                    geom=f['geometry']
                    typ=geom['type']
                    paths=geom['coordinates'] if typ.startswith('Multi') else [geom['coordinates']]
                    style=f['properties'].get('class')
                    if typ.endswith('Polygon'):
                        color='#075572' if layer=='water' else colors.get('park' if layer=='park' else style)
                        if color:
                            for path in paths:
                                if path and len(path[0])>=3:
                                    draw.polygon(xy(path[0]),fill=color)
                                    for hole in path[1:]:draw.polygon(xy(hole),fill='#213541')
                    elif typ.endswith('LineString'):
                        for line in paths:
                            if len(line)<2:continue
                            if layer=='waterway':
                                draw.line(xy(line),fill='#10526a',width=2 if style=='river' else 1)
                            elif style in ('motorway','trunk','primary','secondary','tertiary','rail','minor'):
                                draw.line(xy(line),fill='#3a515b' if style in ('motorway','trunk','primary') else '#2c444e',width=2 if style=='motorway' else 1)
            result.paste(canvas,(ox,oy))
    result.save(out/(f'Paris{z}.png' if world==5 else f'Atlas{world}_{z}.png'))
    print('Saved',z,flush=True)

for z,span,n in [(7,930000,2048),(9,205000,3072),(11,54000,4096)]:
    terrain(z,span,n if world==5 else n//2)
