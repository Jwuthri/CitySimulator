"""Build the central Paris cooling inventory, ODbL, Ville de Paris and Eau de Paris."""
import datetime as dt
import hashlib
import json
import math
from pathlib import Path
import re
import subprocess
import tempfile

OUTPUT = Path(__file__).resolve().parents[2]/'Assets/StreamingAssets/Regions/ParisCooling.json'
API = 'https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/'
PARKS = 'ilots-de-fraicheur-espaces-verts-frais'
WATER = 'fontaines-a-boire'
DAYS = 'lundi mardi mercredi jeudi vendredi samedi dimanche'.split()


def fetch(path):
    for _ in range(3):
        raw = subprocess.run(['curl', '-fsSL', '--max-time', '60', API+path], stdout=subprocess.PIPE)
        if not raw.returncode:
            try:
                return json.loads(raw.stdout), hashlib.sha256(raw.stdout).hexdigest()
            except ValueError:
                pass
    raise ValueError('Paris Data export failed '+path)


def export(key):
    meta, _ = fetch(key)
    rows, digest = fetch(key+'/exports/json')
    info = meta['metas']['default']
    if len(rows) != info['records_count'] or 'ODbL' not in info['license']:
        raise ValueError('Check export completeness and licensing')
    return rows, dict(dataset=key, modified=info['modified'], publisher=info['publisher'],
                      rows=len(rows), sha256=digest)


def central(lat, lon):
    radius = 6378137*math.cos(math.radians(48.859))
    def merc(a):
        return math.log(math.tan(math.radians(90+a)/2))
    return max(abs(math.radians(lon-2.326)), abs(merc(lat)-merc(48.859)))*radius <= 4088


def locations(rows):
    for row in rows:
        p = row['geo_point_2d']
        if p and central(p['lat'], p['lon']):
            yield row, dict(lat=round(p['lat'], 7), lon=round(p['lon'], 7))


def hours(text):
    if not text or text.strip() == '-':
        return [0]*4
    result = []
    for part in text.split('/'):
        match = re.fullmatch(r'(\d{1,2})[h:](\d{2})?\s*-\s*(\d{1,2})[h:](\d{2})?', part.strip())
        if not match:
            raise ValueError(text)
        h, m, hh, mm = map(int, match.groups('0'))
        start, end = h*60+m, hh*60+mm
        if not (0 <= start < end <= 1440 and m < 60 and mm < 60):
            raise ValueError(text)
        result.extend([start, 1440 if end == 1439 else end])
    if len(result) > 4:
        raise ValueError(text)
    return result+[0]*(4-len(result))


def period(text):
    dates = re.findall(r'\d\d/\d\d/\d{2,4}', text or '')
    def parse(s):
        return int(dt.datetime.strptime(s, '%d/%m/%y' if len(s)==8 else '%d/%m/%Y').strftime('%Y%m%d'))
    return (parse(dates[0]), parse(dates[1])) if len(dates)==2 else (0, 0)


def polygons(row):
    g = row['geo_shape']['geometry']
    for rings in ([g['coordinates']] if g['type']=='Polygon' else g['coordinates']):
        xs, ys = zip(*rings[0])
        yield min(xs), max(xs), min(ys), max(ys), rings


def contains(poly, x, y):
    left, right, bottom, top, rings = poly
    if not (left <= x <= right and bottom <= y <= top):
        return False
    inside = False
    for ring in rings:
        a, b = ring[-1]
        for c, d in ring:
            if (b > y) != (d > y) and x < a+(y-b)*(c-a)/(d-b):
                inside = not inside
            a, b = c, d
    return inside


def build():
    greens, parks = export(PARKS)
    taps, water = export(WATER)
    sites, gates, seen = [], [], set()
    for r, p in locations(greens):
        if r['type'] not in ('Promenades ouvertes', "Jardins d'Etat") or r['statut_ouverture'] not in (None,'Ouvert'):
            continue
        key = p['lat'], p['lon']
        if key in seen:
            continue
        seen.add(key)
        first, last = period(r['horaires_periode'])
        windows = [v for day in DAYS for v in hours(r['horaires_'+day])]
        always = r['ouvert_24h']=='Oui' or windows == [0,1440,0,0]*7
        if not always and not any(windows):
            continue
        gates.extend((len(sites), poly) for poly in polygons(r))
        sites.append(dict(**p, name=r['nom'].strip(), id=str(r['identifiant'] or r['nsq_espace_vert']),
                          first=first, last=last, hours=windows, always=always,
                          extended=r['canicule_ouverture']=='Oui', available=True, gate=-1, tap=False))
    for r, p in locations(taps):
        gate = next((i for i, poly in gates if contains(poly, p['lon'], p['lat'])), -1)
        address = r['no_voirie_pair'] or r['no_voirie_impair'] or ''
        name = (address+' '+(r['voie'] or r['modele'] or 'Fontaine')).strip()
        sites.append(dict(**p, name=name, id=r['gid'], tap=True, available=r['dispo']=='OUI',
                          gate=gate, restricted=r['type_objet']=='FONTAINE_BOIS'))
    if len(seen)<200 or sum(s['tap'] and s['available'] for s in sites)<300:
        raise ValueError('Unexpected central coverage')
    doc = dict(version=1, captured=dt.datetime.now(dt.timezone.utc).date().isoformat(),
               license='ODbL 1.0', sources=[parks,water], sites=sites)
    with tempfile.NamedTemporaryFile('w', dir=OUTPUT.parent, delete=False, encoding='utf8') as f:
        json.dump(doc, f, ensure_ascii=False, allow_nan=False, separators=(',', ':'))
        f.write('\n')
    Path(f.name).chmod(0o644)
    Path(f.name).replace(OUTPUT)
    print(len(sites), 'central sites')


if __name__ == '__main__':
    build()
