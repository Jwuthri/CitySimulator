"""Build the offline Paris crime map from SSMSI counts and Paris Data polygons."""
import csv
import gzip
import hashlib
import json
import math
import sys
from pathlib import Path
from urllib.request import urlopen

import mapbox_earcut
import numpy as np
from shapely import coverage_simplify
from shapely.geometry import Polygon, Point

ROOT = Path(__file__).resolve().parents[2]
CACHE = ROOT / 'Build/inputs/ParisCrime'
OUTPUT = ROOT / 'Assets/StreamingAssets/Regions/ParisCrime.json'
RELEASE = ('https://static.data.gouv.fr/resources/bases-statistiques-communale-departementale-et-regionale-de-la-'
           'delinquance-enregistree-par-la-police-et-la-gendarmerie-nationales/20260709-115942/'
           'donnee-data.gouv-2025-geographie2026-produit-le2026-06-25.csv.gz')
DEPARTMENTS = RELEASE.split('/20260709')[0] + '/20260709-120038/donnee-dep-data.gouv-2025-geographie2026-produit-le2026-06-25.csv'
CITY = 'https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/arrondissements/exports/geojson'
YEAR = 2025
# Only complete series. Keep the publisher's unit for each, never sum unlike units.
SERIES = {
    'Vols sans violence contre des personnes': ('Victime entendue', 'Nonviolent theft', 'victims interviewed'),
    'Cambriolages de logement': ('Infraction', 'Home burglary', 'offences'),
    'Vols violents sans arme': ('Infraction', 'Unarmed robbery', 'offences'),
    'Destructions et dégradations volontaires': ('Infraction', 'Criminal damage', 'offences'),
    'Vols de véhicule': ('Véhicule', 'Vehicle theft', 'vehicles'),
    'Vols dans les véhicules': ('Véhicule', 'Theft from vehicles', 'vehicles'),
    'Vols d\'accessoires sur véhicules': ('Véhicule', 'Vehicle parts theft', 'vehicles'),
    'Escroqueries et fraudes aux moyens de paiement': ('Victime', 'Scams and payment fraud', 'victims'),
}
CODES = range(75101, 75121)


def source(name, url, digest):
    path = CACHE / name
    if '--fetch' in sys.argv:
        with urlopen(url, timeout=180) as response:
            raw = response.read()
        if name.endswith('.json') and raw.startswith(b'\x1f\x8b'):
            raw = gzip.decompress(raw)
        CACHE.mkdir(parents=True, exist_ok=True)
        path.write_bytes(raw)
    if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
        raise ValueError(f'{name} changed. Review release, units and geography before updating.')
    return path


def counts(path):
    rows = {}
    with gzip.open(path, 'rt', encoding='utf-8-sig') as data:
        if next(csv.reader([next(data)], delimiter=';'))[:7] != [
                'CODGEO_2026','annee','indicateur','unite_de_compte','nombre','taux_pour_mille','est_diffuse']:
            raise ValueError('Unexpected SSMSI columns')
        for line in data:
            if not line.startswith('"751'):
                continue
            code, year, category, unit, n, _, status = next(csv.reader([line], delimiter=';'))[:7]
            key = int(code), int(year), category
            if key[0] not in CODES or key[1] not in (YEAR-1, YEAR) or category not in SERIES:
                continue
            if key in rows or status != 'diff' or unit != SERIES[category][0] or not n.isdecimal():
                raise ValueError(f'Duplicate, suppressed or invalid row {key}')
            rows[key] = int(n)
    if len(rows) != len(CODES)*len(SERIES)*2:
        raise ValueError('Incomplete Paris series')
    return rows


def project(lon, lat):
    # ParisGeo.World in the player
    radius = 6378137*math.cos(math.radians(48.859))
    def mercator(y):
        return math.log(math.tan(math.radians(90+y)/2))
    return (4088+radius*math.radians(lon-2.326), 4088+radius*(mercator(lat)-mercator(48.859)))


def compile_map():
    rows = counts(source('communes.csv.gz', RELEASE, 'bb17d7c142c96da85297071c8505c1fde32779909cd1f7463c0421a43ec2ee74'))
    # Paris department 75 covers exactly the 20 arrondissements. Check the
    # totals against the separate departmental file before publishing.
    dep = source('departements.csv', DEPARTMENTS, '05fd70cbfe72f694826a8431630aa798071ab1f653b61fafbfc90a816b0122b1')
    with dep.open(encoding='utf-8-sig') as f:
        totals = {(int(r[2]), r[3]): (r[4], int(r[5])) for r in csv.reader(f, delimiter=';')
                  if r[0]=='75' and r[3] in SERIES and r[2] in (str(YEAR-1), str(YEAR))}
    for year in (YEAR-1, YEAR):
        for key, (unit, _, _) in SERIES.items():
            if totals[year, key] != (unit, sum(rows[c,year,key] for c in CODES)):
                raise ValueError(f'Paris total mismatch for {year} {key}')
    geo = source('arr.json', CITY, 'b16dbdc2a5f19bbfff1d9644102695694645d8d90ce6c53b582da13e5b178729')
    features = json.loads(geo.read_bytes())['features']
    by_code = {int(f['properties']['c_arinsee']): f for f in features}
    if len(features) != 20 or set(by_code) != set(CODES):
        raise ValueError('Unexpected districts')
    rings = [Polygon([project(*p) for p in by_code[c]['geometry']['coordinates'][0]]) for c in CODES]
    districts = []
    for c, poly in zip(CODES, coverage_simplify(rings, 7)):
        xy = np.array(poly.exterior.coords[:-1]).round(1)
        triangles = mapbox_earcut.triangulate_float64(xy, np.array([len(xy)], dtype=np.uint32))
        area = sum(Polygon(t).area for t in xy[triangles].reshape(-1,3,2))
        if not poly.is_valid or abs(area - Polygon(xy).area) > .1:
            raise ValueError(f'Broken polygon {c}')
        # Choose a point in the built-up area, away from the two large woods.
        center = {75112: project(2.395,48.841), 75116: project(2.27,48.86)}.get(c, poly.centroid.coords[0])
        if not poly.contains(Point(center)):
            raise ValueError(f'Invalid label anchor {c}')
        districts.append(dict(name=by_code[c]['properties']['l_aroff'], code=c,
                              x=round(center[0]), z=round(center[1]), xy=xy.flatten().tolist(),
                              triangles=triangles.tolist(), current=[rows[c,YEAR,k] for k in SERIES],
                              previous=[rows[c,YEAR-1,k] for k in SERIES]))
    series = [dict(name=name, unit=unit, simulate=original=='Infraction') for original,name,unit in SERIES.values()]
    return json.dumps(dict(year=YEAR, series=series, districts=districts), ensure_ascii=False, separators=(',',':'))+'\n'


if __name__ == '__main__':
    result = compile_map()
    if '--check' in sys.argv:
        if OUTPUT.read_text() != result:
            raise ValueError('Player file differs from source')
    else:
        OUTPUT.write_text(result)
    data = json.loads(result)
    for i, s in enumerate(data['series']):
        print(s['name'], *(sum(d[k][i] for d in data['districts']) for k in ('previous','current')), s['unit'])
