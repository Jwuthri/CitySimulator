"""Aggregate Paris emergency department visits for the game. No individual records."""
import collections
import datetime as dt
import json
import math
from pathlib import Path
import statistics
import tempfile
from zoneinfo import ZoneInfo

import requests

DREES = ('https://data.drees.solidarites-sante.gouv.fr/api/explore/v2.1/catalog/datasets/'
         'series_longues_passages_urgences_2017_2023')
ODISSE = ('https://odisse.santepubliquefrance.fr/api/explore/v2.1/catalog/datasets/'
          'grippe-passages-aux-urgences-et-actes-sos-medecins-departement')
ALL_AGES = "dep='75' and sursaud_cl_age_gene='Tous âges'"
OUTPUT = Path(__file__).resolve().parents[2]/'Assets/StreamingAssets/Regions/ParisHealth.json'
POLL = 24*3600


def number(value, upper):
    if type(value) not in (int, float) or not math.isfinite(value) or not 0 <= value <= upper:
        raise ValueError("Out of range Paris health value")
    return value


def flu_week(row):
    day = dt.date.fromisoformat(row['date_complet'])
    year, week, weekday = day.isocalendar()
    if (row['dep'] != '75' or row['sursaud_cl_age_gene'] != 'Tous âges' or weekday != 1
            or row['semaine'] != f'{year}-S{week:02d}'):
        raise ValueError('Unexpected flu geography, age or week')
    return day, number(row['taux_passages_grippe_sau'], 100000)


def profile(visits, flu):
    """Fit month × weekday relative loads. Normalize against the 2023 calendar."""
    daily = {}
    for row in visits:
        day = dt.date.fromisoformat(row['date'])
        n = number(row['nb_passages'], 10000)
        if day in daily or row['dep'] != '75' or n == 0:
            raise ValueError('Wrong department, duplicate or zero visit count')
        daily[day] = n
    first, end = dt.date(2017, 1, 1), dt.date(2024, 1, 1)
    if set(daily) != {first+dt.timedelta(days=i) for i in range((end-first).days)}:
        raise ValueError('Incomplete DREES series')
    annual = {y: statistics.mean(n for d, n in daily.items() if d.year == y) for y in range(2017, 2024)}
    buckets = collections.defaultdict(list)
    def key(day):
        return (day.month-1)*7 + day.weekday()
    for day, n in daily.items():
        buckets[key(day)].append(n/annual[day.year])
    ratios = [statistics.median(buckets[k]) for k in range(84)]
    scale = statistics.mean(ratios[key(d)] for d in daily if d.year == 2023)
    rates = [flu_week(row) for row in flu]
    if sorted(d for d, _ in rates) != [dt.date(2021, 1, 4)+dt.timedelta(weeks=i) for i in range(156)]:
        raise ValueError('Incomplete flu reference series')
    return dict(version=1, source='DREES 2017–23 · Santé publique France / Odissé 2021–23',
                department='75', days=len(daily), weeks=len(rates), dailyVisits=round(annual[2023], 4),
                calendar=[round(v/scale, 6) for v in ratios],
                fluMedian=[round(statistics.median(n for d, n in rates if d.month == m), 4) for m in range(1, 13)])


def weekly(i, get, now):
    """Paris only. Only completed local weeks with a reported all-ages ED numerator."""
    if i != 5:
        return None
    zone = ZoneInfo('Europe/Paris')
    today = dt.datetime.fromtimestamp(now, zone).date()
    monday = today - dt.timedelta(days=today.weekday())
    where = ALL_AGES + f" and date_complet<date'{monday}' and taux_passages_grippe_sau is not null"
    query = get(ODISSE+'/records', where=where, order_by='date_complet desc', limit=1)
    day, rate = flu_week(query['results'][0])
    if not monday-dt.timedelta(days=14) <= day < monday:
        raise ValueError('Expired or incomplete flu week')
    observed = int(dt.datetime.combine(day, dt.time.min, zone).timestamp())
    return dict(source='Santé publique France · Odissé / OSCOUR', observed=observed,
                rows=[dict(at=observed, value=rate, text=day.isoformat())])


def build():
    def export(url, where, field):
        r = requests.get(url+'/exports/json', params=dict(where=where, order_by=field),
                         timeout=(6, 45), headers={'User-Agent': 'Tidehaven local map viewer/1.0'})
        r.raise_for_status()
        return r.json()
    doc = profile(export(DREES, "dep='75'", 'date'),
                  export(ODISSE, ALL_AGES+" and date_complet>=date'2021-01-01' and date_complet<date'2024-01-01'", 'date_complet'))
    with tempfile.NamedTemporaryFile('w', dir=OUTPUT.parent, delete=False, encoding='utf-8') as tmp:
        json.dump(doc, tmp, ensure_ascii=False, allow_nan=False, separators=(',', ':'))
        tmp.write('\n')
    Path(tmp.name).chmod(0o644)
    Path(tmp.name).replace(OUTPUT)
    print(doc['days'], 'DREES days,', doc['weeks'], 'flu weeks,', doc['dailyVisits'], 'ED visits/day in 2023')


if __name__ == '__main__':
    build()
