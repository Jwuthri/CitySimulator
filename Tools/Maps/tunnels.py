"""Upgrade the seven installed street surveys using the cached OpenFreeMap tiles."""
from pathlib import Path
from compile import add_bore, config, out, layer_features, write_bores


def extract(key):
    size, x, z, tiles = config(key)
    lines = []
    for a,b in tiles:
        folder=Path("Build/ParisImport/world") if key==5 else Path("Build/inputs/World")
        path=folder/(f'{a}-{b}.pbf' if key==5 else f'{a}_{b}.pbf')
        if not path.exists():
            path=Path("Build/inputs")/f'{a}_{b}.pbf'
        ox,oz=4088+(a-x)*size,4088+(z-b-1)*size
        bounds=max(-8,ox),max(-8,oz),min(8184,ox+size),min(8184,oz+size)
        if bounds[0]>=bounds[2] or bounds[1]>=bounds[3]:continue
        layer=layer_features(path).get('transportation')
        if not layer:continue
        scale=size/layer['extent']
        def local(coords):return [(ox+u*scale,oz+v*scale) for u,v in coords]
        for item in layer['features']:
            p=item['properties']
            if p.get('brunnel')=='tunnel':
                add_bore(lines,p,item['geometry'],local,bounds)
    if not lines:
        raise ValueError(f'No underground roads found in survey {key}')
    write_bores(out,key,lines)
    print(key,len(lines),'tunnel sections',flush=True)


if __name__=='__main__':
    for city in range(5,12):
        extract(city)
