#!/usr/bin/env python3
"""Refresh the installed Bélib' directory. See docs/PARIS-CHARGING.md."""
import datetime as dt
import gzip
import json
import math
from pathlib import Path
import re
import subprocess
import tempfile


OUTPUT = Path(__file__).resolve().parents[2] / 'Assets/StreamingAssets/Regions/ParisCharging.json'
DATASET = 'belib-points-de-recharge-pour-vehicules-electriques-disponibilite-temps-reel'
BASE = 'https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/' + DATASET
LIVE = BASE + '/exports/json?select=id_pdc,statut_pdc,last_updated'
LICENSE = 'https://opendatacommons.org/licenses/odbl/1-0/'


def inside(site):
    scale = 6378137 * math.cos(math.radians(48.859))
    def north(lat):
        return scale * math.asinh(math.tan(math.radians(lat)))
    return (-4096 <= math.radians(site['lon'] - 2.326) * scale < 4096 and
            -4096 <= north(site['lat']) - north(48.859) < 4096)


def fetch(url):
    data = subprocess.check_output(['curl', '--compressed', '-fsSL', '--retry', '2',
                                    '--max-time', '30', url])
    if data.startswith(b'\x1f\x8b'):
        data = gzip.decompress(data)
    return json.loads(data)


def build(rows, expected, edition):
    if not 1800 <= len(rows) == expected <= 8000:
        raise ValueError('Unexpected Bélib’ export size or incomplete export')
    seen, sites = set(), {}
    missing = 0
    for row in rows:
        port = row['id_pdc']
        if not re.fullmatch(r'[a-zA-Z0-9*_-]{5,64}', port) or port in seen:
            raise ValueError('Duplicate or invalid connector ID')
        seen.add(port)
        p = row['coordonneesxy']
        if not p:
            missing += 1
            continue
        lat, lon = p['lat'], p['lon']
        name = ' '.join(row['adresse_station'].split())
        if not name or not (48.79 <= lat <= 48.92 and 2.22 <= lon <= 2.47):
            raise ValueError('Unexpected address or position')
        site = sites.setdefault((lat, lon), dict(lat=lat, lon=lon, name=name, ids=[]))
        if site['name'] != name:
            raise ValueError('Ambiguous address at a shared coordinate')
        site['ids'].append(port)
    if missing > len(rows) // 10 or len(sites) < 350:
        raise ValueError('Bélib’ geocoding coverage dropped')
    for site in sites.values():
        site['ids'].sort()
    return dict(version=1, edition=edition, source="Ville de Paris · Bélib’", license=LICENSE,
                url='https://opendata.paris.fr/explore/dataset/' + DATASET + '/',
                skipped=missing, sites=[sites[k] for k in sorted(sites)])


def directory():
    meta = fetch(BASE)['metas']['default']
    if 'ODbL' not in meta['license']:
        raise ValueError('Review the dataset license')
    rows = fetch(BASE + '/exports/json?select=id_pdc,adresse_station,coordonneesxy')
    return build(rows, meta['records_count'], dt.datetime.now(dt.timezone.utc).date().isoformat())


if __name__ == '__main__':
    doc = directory()
    with tempfile.NamedTemporaryFile('w', encoding='utf8', dir=OUTPUT.parent, delete=False) as tmp:
        json.dump(doc, tmp, ensure_ascii=False, allow_nan=False, separators=(',', ':'))
        tmp.write('\n')
    f = Path(tmp.name)
    f.chmod(0o644)
    f.replace(OUTPUT)
    print(len(doc['sites']), 'sites,', sum(len(s['ids']) for s in doc['sites']), 'mapped connectors,',
          doc['skipped'], 'unmapped')
