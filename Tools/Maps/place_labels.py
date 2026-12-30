"""Supplement Places6–11 with street labels, neighbourhoods and Paris POIs.
Run from the project root after world_streets.py and the Paris map import.
All inputs are cached OpenFreeMap z14 vector tiles.
"""
from pathlib import Path
import math
import mapbox_vector_tile
from mapbox_vector_tile.Mapbox import vector_tile_pb2
from regions import cache, config, out, regions

KIND = {'railway': 0, 'station': 0, 'subway': 0, 'bus': 1, 'ferry_terminal': 1,
        'shop': 2, 'restaurant': 3, 'cafe': 3, 'bar': 3, 'office': 4, 'college': 4,
        'attraction': 5, 'museum': 5, 'theatre': 5, 'art_gallery': 5, 'hospital': 6, 'park': 7}


def labels(city):
    size, cx, cy, tiles = config(city)
    points, roads = set(), {}
    for a, b in tiles:
        path = cache / 'World' / f'{a}_{b}.pbf'
        if city == 5 and not path.exists():
            path = Path(f'Build/ParisImport/world/{a}-{b}.pbf')
        raw = vector_tile_pb2.tile()
        raw.ParseFromString(path.read_bytes())
        for layer in raw.layers:
            if layer.name not in ('transportation_name', 'place', 'poi'):
                continue
            tile = vector_tile_pb2.tile()
            tile.layers.add().CopyFrom(layer)
            data = mapbox_vector_tile.decode(tile.SerializeToString())[layer.name]
            extent = data['extent']

            def project(p):
                return round(4088+size*(a+p[0]/extent-cx)), round(4088+size*(cy-b-1+p[1]/extent))

            for feature in data['features']:
                props, geom = feature['properties'], feature['geometry']
                name = props.get('name_en') or props.get('name:latin') or props.get('name')
                if not name:
                    continue
                name = ' '.join(name.split())
                kind = props.get('class')
                coords = geom['coordinates']
                if layer.name == 'transportation_name':
                    if geom['type'] not in ('LineString', 'MultiLineString') or kind in ('rail', 'ferry', 'transit'):
                        continue
                    # Use an actual mapped segment, even for curved or disconnected streets.
                    for line in (coords if geom['type'] == 'MultiLineString' else [coords]):
                        for u, v in zip(line, line[1:]):
                            x, z = project(((u[0]+v[0])/2, (u[1]+v[1])/2))
                            if min(x, z) >= 0 and max(x, z) < 8176:
                                roads[name] = max(roads.get(name, (0, 0, 0)), (math.dist(u, v), x, z))
                elif geom['type'] == 'Point':
                    if layer.name == 'place':
                        if kind not in ('neighbourhood', 'suburb', 'quarter', 'borough', 'square'):
                            continue
                        code = 9
                    elif kind in KIND:
                        if city != 5:
                            continue  # Already in PlacesN.json
                        code = KIND[kind]
                    elif kind in ('stadium', 'monument', 'historic', 'viewpoint', 'university', 'place_of_worship', 'library'):
                        code = 10
                    else:
                        continue
                    x, z = project(coords)
                    if min(x, z) >= 0 and max(x, z) < 8176:
                        points.add((code, x, z, name))
    points.update((8, x, z, name) for name, (_, x, z) in roads.items())
    return sorted(points)


if __name__ == '__main__':
    rows = []
    for city in regions:
        entries = labels(city)
        print(regions[city][0], len(entries), flush=True)
        rows.extend(f'{city}\t{kind}\t{x}\t{z}\t{name}\n' for kind, x, z, name in entries)
    (out / 'MapLabels.tsv').write_text(''.join(rows), encoding='utf-8')
