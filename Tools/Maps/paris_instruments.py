"""Read the operator benchmarks and representative service dates used by paris_ridership."""
import collections
import csv
import datetime
import io
import json
from pathlib import Path
import zipfile

ROOT=Path(__file__).resolve().parents[2]
RAIL=ROOT/'Build/ParisImport'
INPUT=ROOT/'Build/inputs/ParisHistory'
DATES=('20270108','20261229','20270123','20270102','20270117')
BANDS=('Avant 6h','De 6h à 10h','De 10h à 16h','De 16h à 20h','Après 20h')


def services():
    """Get full train paths, joining platforms by parent and keeping service after midnight."""
    with zipfile.ZipFile(RAIL/'idf.zip') as z:
        def rows(name):
            return csv.DictReader(io.TextIOWrapper(z.open(name+'.txt'),encoding='utf-8-sig'))
        cache=RAIL/('ridership-'+str(z.getinfo('stop_times.txt').CRC)+'-'+'-'.join(DATES)+'.json')
        if cache.exists():
            return json.loads(cache.read_bytes())
        ids={f['properties']['idrefligc']:f['properties']['res_com']
             for f in json.loads((RAIL/'stations.geojson').read_bytes())['features']}
        lines={r['route_id']:ids[r['route_id'][5:]] for r in rows('routes')
               if r['route_type'] in ('1','2') and r['route_short_name']!='TER'}
        platforms={r['stop_id']:r['parent_station'] for r in rows('stops')}
        days=collections.defaultdict(set)
        for r in rows('calendar'):
            for d,date in enumerate(DATES):
                weekday=('monday','tuesday','wednesday','thursday','friday','saturday','sunday')[datetime.datetime.strptime(date,'%Y%m%d').weekday()]
                if r[weekday]=='1' and r['start_date']<=date<=r['end_date']:
                    days[r['service_id']].add(d)
        for r in rows('calendar_dates'):
            if r['date'] in DATES:
                group=days[r['service_id']]
                (group.add if r['exception_type']=='1' else group.discard)(DATES.index(r['date']))
        trips={r['trip_id'].encode():(lines[r['route_id']],sorted(days[r['service_id']]),[])
               for r in rows('trips') if r['route_id'] in lines and days[r['service_id']]}
        with z.open('stop_times.txt') as f:
            for raw in f:
                trip=trips.get(raw.partition(b',')[0])
                if trip:
                    t=raw.decode().split(',')
                    parent=int(platforms[t[5]].split(':')[-1])
                    trip[2].append((int(t[6]),parent,int(t[2].split(':')[0])%24,int(t[7]!='1')+2*int(t[8]!='1')))
        paths=[(line,days,[(h,hour,flag) for _,h,hour,flag in sorted(calls)]) for line,days,calls in trips.values()]
        cache.write_text(json.dumps(paths,separators=(',',':')))
        return paths


def benchmarks():
    """OMNIL 2025 workbooks, millions of journeys/year, thousands per period, km per journey."""
    import openpyxl
    def book(name):
        return openpyxl.load_workbook(INPUT/name,read_only=True,data_only=True)
    annual=book('fdfm3pcW5A1c7mmE_TCC_trafic_annuel_2025-1-.xlsx')
    daily=book('kNYhneHHSLTIoglw_TCC_trafic_journalier_2025-1-.xlsx')
    lines=list(annual.worksheets[3].values)
    modes=list(annual.worksheets[2].values)
    period=list(daily.worksheets[2].values)
    distance=list(annual.worksheets[5].values)
    assert lines[7][-1]==period[43][5]==distance[50][27]==modes[22][28]==2025
    annual.close()
    daily.close()
    shares={'METRO '+r[0].split()[1].rstrip('*'):r[-1] for r in lines[8:24]}
    assert abs(sum(shares.values())-lines[24][-1])<.02
    metro={(d,b):round(period[44+d*5+b][5]*1000) for d in range(3) for b in range(5)}
    # SNCF publishes the V branch under line C, axis V.
    rail=collections.Counter()
    with (INPUT/'montants.csv').open(encoding='utf-8-sig') as f:
        for r in csv.DictReader(f,delimiter=';'):
            code='V' if r['axe']=='V' else r['ligne']
            line=('RER ' if code in 'ABCDE' else 'TRAIN ')+code
            rail[line,('JOB','SAM','DIM').index(r['type_jour']),BANDS.index(r['tranche_horaire'])]+=int(r['somme_de_montants'])
    return shares,metro,rail,(distance[54][27],distance[53][27]),modes[24][28]/modes[23][28]


# Reference seating including folding seats where available, not crush capacity.
# Mixed fleets and train lengths use representative consists (see Maps README).
SEATS={
    'METRO 1':216,'METRO 2':158,'METRO 3':266,'METRO 3bis':160,
    'METRO 4':216,'METRO 5':158,'METRO 6':202,'METRO 7':246,
    'METRO 7bis':144,'METRO 8':246,'METRO 9':158,'METRO 10':266,
    'METRO 11':154,'METRO 12':266,'METRO 13':188,'METRO 14':260,'METRO 18':162,
    'RER A':956,'RER B':432,'RER C':1000,'RER D':1000,'RER E':1000,
    'TRAIN H':944,'TRAIN J':760,'TRAIN K':944,'TRAIN L':760,'TRAIN N':1000,
    'TRAIN P':944,'TRAIN R':1000,'TRAIN U':800,'TRAIN V':800,
}


def factors(raw,names):
    """Fit direct journeys by line and time band, keeping within-band station profiles."""
    shares,metro,rail,km,operator_ratio=benchmarks()
    lines=[names.index(l) for l in shares]
    # Fit a representative school week to the published annual line mix.
    # Annual journeys and full-service day averages have different denominators.
    weight=(5,1,1)
    target=sum(n*weight[d] for (d,b),n in metro.items())
    desired={l:shares[names[l]]*target/sum(shares.values()) for l in lines}
    scale=collections.defaultdict(lambda:1.)
    for _ in range(30):
        for l in lines:
            n=sum(raw[l,2*d,b]*scale[l,d,b]*weight[d] for d,b in metro)
            for d,b in metro:scale[l,d,b]*=desired[l]/n
        for (d,b),trips in metro.items():
            total=sum(raw[l,2*d,b]*scale[l,d,b] for l in lines)
            for l in lines:scale[l,d,b]*=trips/total
    for l in lines:
        measured=sum(raw[l,2*d,b]*scale[l,d,b]*weight[d] for d,b in metro)
        assert abs(measured-desired[l])<1
    for (d,b),n in metro.items():
        assert abs(sum(raw[l,2*d,b]*scale[l,d,b] for l in lines)-n)<1
    # A and B include two operators. Estimate their combined full-service
    # volume using the annual RATP/SNCF ratio, keep IDFM time and line mix.
    ab=('RER A','RER B')
    ratp=sum(n*weight[d] for (_,d,b),n in rail.items())*operator_ratio
    joint=ratp+sum(n*weight[d] for (name,d,b),n in rail.items() if name in ab)
    base=sum(raw[names.index(name),2*d,b]*weight[d] for name in ab for d,b in metro)
    for name in ab:
        for d,b in metro:scale[names.index(name),d,b]=joint/base
    for (name,d,b),n in rail.items():
        if name in ab:continue
        l=names.index(name)
        if raw[l,2*d,b]>0:
            # E's counts predate the extension. Keep larger current estimates.
            if name=='RER E':n=max(n,raw[l,2*d,b])
            scale[l,d,b]=n/raw[l,2*d,b]
    print('Fitted metro line shares, Saturday 20h to service end',metro[1,4],'journeys')
    return scale,km
