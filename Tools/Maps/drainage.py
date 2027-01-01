"""Offline sewer and drainage layers for Live Cities. Run from project root."""
from collections import Counter
from enum import IntEnum
import gzip
import json
import math
import struct
import sys
import time

import requests
from regions import cache, out, regions, mercator, config

root = cache / 'drainage'
cd92 = 'https://opendata.hauts-de-seine.fr/api/explore/v2.1/catalog/datasets/collecteurs-du-reseau-departemental-dassainissement'
wfs = 'https://api.data.amsterdam.nl/v1/wfs/leidingeninfrastructuur/'


class Kind(IntEnum):  # LiveDrainage.Kind
    Sewer, Storm, Combined, Channel, Culvert, Access, Inlet, Unknown = range(8)


def read(file, url, **params):
    path = root / file
    if path.exists():
        return json.loads(path.read_bytes())
    with requests.get(url, params=params, timeout=240,
                      headers={'User-Agent': 'Tidehaven City Simulator local research/1.0'}) as response:
        response.raise_for_status()
        data = response.json()
        if 'remark' in data:
            raise ValueError(data['remark'])
        tmp = path.with_suffix('.part')
        tmp.write_bytes(response.content)
        tmp.replace(path)
    if 'overpass' in url:
        time.sleep(10)
    return data


def osm_kind(t, node):
    if node:
        cover = t.get('manhole')
        if cover == 'sewer':
            return Kind.Access
        if (cover in ('drain', 'rainwater') or t.get('inlet') in ('grate', 'kerb_grate', 'screen')
                or t.get('highway') == 'storm_drain' or t.get('man_made') == 'storm_drain'):
            return Kind.Inlet
        if t.get('man_made') == 'manhole' and cover in (None, '*', 'yes'):
            return Kind.Unknown
    elif t.get('substance') in ('sewage', 'wastewater', 'sewer') or t.get('waterway') == 'sewer' or t.get('tunnel') == 'sewer':
        return Kind.Sewer
    elif t.get('substance') in ('stormwater', 'rainwater'):
        return Kind.Storm
    elif t.get('waterway') == 'drain':
        return Kind.Culvert if t.get('tunnel') in ('culvert', 'yes', 'pipe') else Kind.Channel


def osm(city):
    _, a, b, *_ = regions[city]
    u = .103 if city == 5 else .037
    d = u / math.cos(math.radians(a))
    box = f'({a-u:.5f},{b-d:.5f},{a+u:.5f},{b+d:.5f})'
    tags = ['node["man_made"~"^(manhole|storm_drain|drain|sewer|gully|street_drain)$"]',
            'node["manhole"]', 'node["inlet"]', 'node["highway"="storm_drain"]',
            'way["man_made"="pipeline"]["substance"~"sew|rain|storm|waste|drain"]',
            'way["waterway"~"^(drain|sewer)$"]', 'way["tunnel"="sewer"]']
    query = '[out:json][timeout:90];(' + ''.join(t + box + ';' for t in tags) + ');out geom;'
    data = read(f'{city}.json', 'https://overpass-api.de/api/interpreter', data=query)
    if 'remark' in data:
        raise ValueError(data['remark'])
    for r in data['elements']:
        node = r['type'] == 'node'
        # Use a single inventory for each type where city registers exist.
        if city == 12 or (node and city in (6, 7)):
            continue
        t = r['tags']
        kind = osm_kind(t, node)
        if kind is None:
            continue
        pts = [r] if node else r['geometry']
        yield kind, 0, t.get('name') or str(r['id']), [(p['lon'], p['lat']) for p in pts]


def waternet(layer):
    start = 0
    while True:
        page = 1 + start // 200000
        file = layer + (f'-{page}' if page > 1 else '') + '.json'
        data = read(file, wfs, SERVICE='WFS', VERSION='2.0.0', REQUEST='GetFeature',
                    TYPENAMES='waternet_riool' + layer, OUTPUTFORMAT='geojson',
                    COUNT=200000, SRSNAME='EPSG:4326', STARTINDEX=start)
        count = len(data['features'])
        if count != data['numberReturned'] or count == 0:
            raise ValueError('Incomplete Waternet page')
        for row in data['features']:
            p = row['properties']
            if p['status'] != 'In bedrijf':
                continue
            typ = p['soort']
            pts = row['geometry']['coordinates']
            if layer == 'knopen':
                if typ not in ('Rioolput', 'Kolk'):
                    continue
                kind = Kind.Access if typ == 'Rioolput' else Kind.Inlet
                pts = [pts]
            else:
                if typ not in ('Rioolleiding', 'Drain', 'Transportleiding') or p['type_leiding'] == 'Luchtpersleiding':
                    continue
                kind = {'Hemelwaterriool': Kind.Storm, 'Gemengd riool': Kind.Combined,
                        'Drainage leiding': Kind.Culvert}.get(p['type_leiding'], Kind.Sewer)
            yield kind, 4, str(p['objectnummer']), pts
        if not any(link['rel'] == 'next' for link in data.get('links', [])):
            return
        if count != 200000:
            raise ValueError('Unexpected Waternet paging')
        start += count


def records(city):
    if city != 12:
        yield from osm(city)
    if city == 5:
        for row in read('cd92.geojson', cd92 + '/exports/geojson')['features']:
            p = row['properties']
            kind = {'UN': Kind.Combined, 'EU': Kind.Sewer, 'EP': Kind.Storm}[p['reseau']]
            yield kind, 1, p['reseau'] + ' · ' + p['codinsee'], row['geometry']['coordinates']
    if city in (6, 7):
        if city == 6:
            rows = read('sf.json', 'https://data.sf.gov/resource/jtgq-b7c5.json', **{'$limit': 50000})
        else:
            rows = read('nyc.json', 'https://data.cityofnewyork.us/resource/2w2g-fk3i.json',
                        **{'$limit': 50000, '$select': 'unitid,latitude,longitude',
                           '$where': 'within_box(the_geom,40.784,-74.035,40.710,-73.937)'})
        if not 0 < len(rows) < 50000:
            raise ValueError('Empty or truncated catch basin inventory')
        for r in rows:
            if city == 7:
                yield Kind.Inlet, 3, r['unitid'], [(float(r['longitude']), float(r['latitude']))]
            elif 'Drain' in r['drain_type'] or 'Inlet' in r['drain_type']:
                if 'Model ONLY' not in r['drain_type'] and 'no grate' not in r['drain_type'] and 'Bubbler' not in r['drain_type']:
                    yield Kind.Inlet, 2, r['puc_maximo_asset_id'], [r['location']['coordinates']]
    if city == 12:
        yield from waternet('leidingen')
        yield from waternet('knopen')


def generate(city):
    size, cx, cy, _ = config(city)
    span = 11400 if city == 5 else 4095
    def project(pt):
        x, y = mercator(pt[1], pt[0])
        return round(4088 + size * (x - cx), 2), round(4088 + size * (cy - y), 2)
    def inside(p):
        return max(abs(v - 4088) for v in p) <= span

    totals = Counter()
    body = bytearray()
    for kind, src, label, pts in records(city):
        points = list(map(project, pts))
        text = label.encode('utf-8')
        # Keep distinct segments, never bridge gaps at the edge of the extract.
        pairs = [(points[0], points[0])] if kind >= Kind.Access else zip(points, points[1:])
        for a, b in pairs:
            if not inside(a) or not inside(b) or (kind < Kind.Access and math.dist(a, b) < .05):
                continue
            body.extend(struct.pack('<BBffffB', kind, src, *a, *b, len(text)))
            body.extend(text)
            totals[kind.name] += 1
    print(regions[city][0], dict(totals), flush=True)
    path = out / f'Drainage{city}.bin'
    if not body:
        if path.exists():
            raise ValueError('Refusing to replace existing layer with empty data')
        return
    header = struct.pack('<4sII', b'DRN1', city, sum(totals.values()))
    tmp = root / path.name
    tmp.write_bytes(gzip.compress(header + body, mtime=0))
    tmp.replace(path)


if __name__ == '__main__':
    root.mkdir(exist_ok=True, parents=True)
    for city in list(map(int, sys.argv[1:])) or regions:
        generate(city)
