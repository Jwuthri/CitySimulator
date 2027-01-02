"""Rebuild the three-hour station storm replays. Run from the project root."""
import csv
from datetime import datetime, timedelta, timezone
import gzip
import json
import re
import argparse
from xml.etree import ElementTree

import requests
from regions import cache, out

root = cache / 'rainfall'
root.mkdir(exist_ok=True, parents=True)


def fetch(name, url, **params):
    file = root / name
    if not file.exists():
        r = requests.get(url, params=params, timeout=120)
        r.raise_for_status()
        file.write_bytes(r.content)
    return file


def event(city, source, start, minutes, stations):
    assert all(len(q['mm']) * minutes == 180 and all(0 <= v <= 200 for v in q['mm']) for q in stations)
    print(city, source, [round(sum(q['mm']), 2) for q in stations])
    return dict(city=city, source=source, start=int(start.timestamp()), minutes=minutes, gauges=stations)


METEO = 'https://meteofrance.s3.sbg.io.cloud.ovh.net/'
PREFIX = 'data/synchro_ftp/BASE/MIN/MN_75_'


def rain_archive(listing, year):
    # Each January the rolling file changes name. Older periods migrate
    # to the previous or decadal resource. Use only department 75.
    files = []
    for item in ElementTree.fromstring(listing).findall('{*}Contents/{*}Key'):
        match = re.fullmatch(re.escape(PREFIX)+r'(?:(latest|previous)-)?(\d{4})-(\d{4})\.csv\.gz', item.text or '')
        if match and int(match[2]) <= year <= int(match[3]):
            files.append(item.text)
    if len(files) != 1:
        raise ValueError(f'Expected one department 75 rain archive for {year}, found {len(files)}')
    return METEO+files[0]


def paris(refresh=False):
    path = root / 'recent.gz'
    if path.is_file() and not refresh:
        return paris_event(path)
    listing = requests.get(METEO, params={'prefix': PREFIX}, timeout=30)
    listing.raise_for_status()
    url = rain_archive(listing.content, 2026)
    response = requests.get(url, timeout=120)
    response.raise_for_status()
    tmp = path.with_suffix('.part')
    try:
        tmp.write_bytes(response.content)
        storm = paris_event(tmp)
        print('Validated Paris archive', url)
        tmp.replace(path)
        return storm
    finally:
        tmp.unlink(missing_ok=True)


def paris_event(path):
    start = datetime(2026, 5, 10, 13, tzinfo=timezone.utc)
    stamps = {(start + timedelta(minutes=6*i)).strftime('%Y%m%d%H%M'): i-1 for i in range(1, 31)}
    stations = {}
    with gzip.open(path, 'rt') as stream:
        for row in csv.DictReader(stream, delimiter=';'):
            k = stamps.get(row['AAAAMMJJHHMN'])
            if k is None or row['QRR'] not in ('0', '1', '9') or not row['RR']:
                continue
            q = stations.setdefault(row['NUM_POSTE'], dict(name=row['NOM_USUEL'], lat=float(row['LAT']),
                                                            lon=float(row['LON']), mm=[None]*30))
            q['mm'][k] = float(row['RR'])
    if len(stations) != 4 or any(v is None for q in stations.values() for v in q['mm']):
        raise ValueError('Incomplete Paris rain archive')
    return event(5, 'Météo-France · 4 gauges', start, 6, list(stations.values()))


def hourly(city, station, label, day, hour):
    path = fetch(station+'.gz', f'https://data.meteostat.net/hourly/2025/{station}.csv.gz')
    start = datetime.fromisoformat(day).replace(hour=hour, tzinfo=timezone.utc)
    samples = {}
    with gzip.open(path, 'rt') as stream:
        for row in csv.DictReader(stream):
            if row['prcp_source'] in ('isd_lite', 'dwd_poi', 'ghcnh') and row['prcp'] and float(row['temp'] or 0) > 3:
                at = datetime(*(int(row[k]) for k in ('year','month','day','hour')), tzinfo=timezone.utc)
                samples[at] = float(row['prcp'])
    values = [samples[start+timedelta(hours=i)] for i in range(1,4)]
    return event(city, 'Meteostat · '+label, start, 60, [dict(name=station, mm=values)])


def tokyo():
    path = fetch('tokyo.html','https://www.data.jma.go.jp/stats/etrn/view/hourly_s1.php',
                 prec_no=44, block_no=47662, year=2025, month=9, day=11, view='')
    rows = [re.sub('<[^>]*>', ' ', line).split() for line in path.read_text().splitlines() if 'mtx' in line and 'white-space' in line]
    values = {int(row[0]): row[3] for row in rows}
    return event(9, 'JMA · Tokyo', datetime(2025,9,11,4,tzinfo=timezone.utc), 60,
                 [dict(name='47662', mm=[float(values[i]) for i in (14,15,16)])])


def barcelona():
    path = fetch('D5.json','https://analisi.transparenciacatalunya.cat/resource/nzvn-apee.json',
                 codi_estacio='D5', codi_variable=35,
                 **{'$where': "data_lectura between '2025-09-01T00:00:00' and '2025-11-01T00:00:00'", '$limit': 4000})
    start = datetime(2025,9,21,15,30,tzinfo=timezone.utc)
    samples = {r['data_lectura'][:16]: float(r['valor_lectura']) for r in json.loads(path.read_bytes())
               if r['codi_estat']=='V' and r['codi_base']=='SH'}
    values = [samples[(start+timedelta(minutes=i*30)).strftime('%Y-%m-%dT%H:%M')] for i in range(6)]
    return event(10, 'Meteocat · Fabra', start, 30, [dict(name='D5', mm=values)])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--refresh-paris', action='store_true', help='Revalidate the original storm against the latest archive and replace only Paris')
    args = parser.parse_args()
    if args.refresh_paris:
        file = out / 'StormRain.json'
        data = json.loads(file.read_bytes())
        index, = [k for k,q in enumerate(data['storms']) if q['city']==5]
        data['storms'][index] = paris(refresh=True)
        tmp = file.with_suffix('.part')
        tmp.write_text(json.dumps(data, ensure_ascii=False, indent=2)+'\n')
        tmp.replace(file)
        raise SystemExit()
    storms = [paris(), hourly(6,'72494','SFO','2025-11-17',7), hourly(7,'72503','LaGuardia','2025-07-14',22),
              hourly(8,'03772','Heathrow','2025-07-06',11), tokyo(), barcelona(),
              hourly(12,'06240','Schiphol','2025-10-23',0)]
    (out / 'StormRain.json').write_text(json.dumps(dict(storms=storms), ensure_ascii=False, indent=2)+'\n')
