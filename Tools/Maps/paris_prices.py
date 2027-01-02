"""Build a Paris housing reference from Paris Data and Etalab geo-DVF."""
import csv
import gzip
import io
import itertools
import json
import math
from collections import Counter
from pathlib import Path
from statistics import median

import numpy as np
import requests
import shapely
from shapely.geometry import shape, Point

OUTPUT = Path(__file__).resolve().parents[2] / 'Assets/StreamingAssets/Regions/ParisPrices.json'
YEAR = 2025
RENT = 'https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/logement-encadrement-des-loyers/exports/json'
WHERE = f"annee='{YEAR}' and piece=2 and epoque='1946-1970' and meuble_txt='non meublé'"
DVF = f'https://files.data.gouv.fr/geo-dvf/latest/csv/{YEAR}/departements/75.csv.gz'
MIN_SAMPLE = 20


def fetch(url, **params):
    response = requests.get(url, params=params, timeout=90)
    response.raise_for_status()
    return response.content


def read_sales(raw, polygons):
    # A mutation's total can repeat across multiple premises or parcels.
    # Exclude the entire mutation even if only one row is an apartment.
    if raw.startswith(b'\x1f\x8b'):
        raw = gzip.decompress(raw)
    stream = io.StringIO(raw.decode('utf-8-sig'))
    counts = Counter(row['id_mutation'] for row in csv.DictReader(stream))
    stream.seek(0)
    tree = shapely.STRtree(polygons)
    sales = [[] for _ in polygons]
    months = Counter()
    for row in csv.DictReader(stream):
        if (row['nature_mutation'] != 'Vente' or row['type_local'] != 'Appartement'
                or not row['id_mutation'] or counts[row['id_mutation']] != 1):
            continue
        area = float(row['surface_reelle_bati'] or 0)
        if not 9 <= area <= 300 or not row['longitude'] or not row['latitude']:
            continue
        value = float(row['valeur_fonciere'] or 0) / area
        if not 1500 <= value <= 40000:
            continue
        hits = tree.query(Point(float(row['longitude']), float(row['latitude'])), predicate='within')
        if len(hits) == 1:
            sales[hits[0]].append(value)
            months[row['date_mutation'][:7]] += 1
    return sales, months


def build():
    rows = sorted(json.loads(fetch(RENT, where=WHERE)), key=lambda r: r['id_quartier'])
    if [r['id_quartier'] for r in rows] != list(range(1, 81)) or not all(
            str(r['annee']) == str(YEAR) and r['piece'] == 2 and r['epoque'] == '1946-1970'
            and r['meuble_txt'] == 'non meublé' and 10 < r['ref'] < r['max'] < 65 for r in rows):
        raise ValueError('Incomplete or unexpected rent profile')
    polygons = [shape(row['geo_shape']['geometry']).buffer(0) for row in rows]
    sales, months = read_sales(fetch(DVF), polygons)
    if sorted(months) != [f'{YEAR}-{m:02}' for m in range(1, 13)] or min(months.values()) < 100:
        raise ValueError('Incomplete year of apartment sales')

    # Inverse ParisGeo.World at each 16 m tile centre, row major.
    lat = math.radians(48.859)
    offsets = (np.arange(512) * 16 - 4088) / (6378137 * math.cos(lat))
    lon = 2.326 + np.degrees(offsets)
    lat = np.degrees(np.arctan(np.sinh(offsets + math.asinh(math.tan(lat)))))
    grid = np.zeros((512, 512), dtype=np.uint8)
    areas = []
    for row, poly, values in zip(rows, polygons, sales):
        qid = row['id_quartier']
        hit = shapely.contains_xy(poly, lon, lat[:, None])
        grid[hit] = qid
        tile = -1
        if hit.any():
            z, x = np.nonzero(hit)
            i = np.argmin((x-x.mean())**2 + (z-z.mean())**2)
            tile = int(z[i]*512 + x[i])
        areas.append(dict(name=row['nom_quartier'], id=qid, tile=tile, reference=row['ref'],
                          ceiling=row['max'], sales=len(values), price=round(median(values)) if len(values)>=MIN_SAMPLE else 0))
    if np.count_nonzero(grid) < grid.size * .85 or len(set(grid.flat) - {0}) < 50:
        raise ValueError('Invalid Paris housing geography')
    # Run length followed by quartier ID, with zero for outside Paris.
    runs = []
    for qid, group in itertools.groupby(grid.flat):
        runs.extend((sum(1 for _ in group), int(qid)))
    return dict(year=YEAR, reference=median(r['ref'] for r in rows), price=round(median(itertools.chain(*sales))),
                sales=sum(months.values()), areas=areas, runs=runs)


if __name__ == '__main__':
    data = build()
    OUTPUT.write_text(json.dumps(data, ensure_ascii=False, separators=(',', ':')) + '\n', encoding='utf-8')
    print(data['year'], data['sales'], 'sales, citywide median', data['price'], '€/m², median reference rent',
          data['reference'], '€/m²/month,', len(data['runs'])//2, 'runs')
