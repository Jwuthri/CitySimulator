"""Public observations -> anonymous point/time distributions for the street model."""
import json, csv, io, zipfile, re, struct, requests
from pathlib import Path
from collections import defaultdict
from datetime import datetime,timedelta
from zoneinfo import ZoneInfo
from xml.etree import ElementTree as ET
from regions import config,mercator,out,cache

def get(url,**params):
    r=requests.get(url,params=params,timeout=90)
    r.raise_for_status()
    return r

def project(i,a,b):
    size,cx,cy,_=config(i)
    x,y=mercator(float(a),float(b))
    return round(4088+size*(x-cx),1),round(4088+size*(cy-y),1)

def paris(tmp):
    url='https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/comptage-velo-donnees-compteurs/'
    fields='id_compteur,coordinates,sum_counts,date'
    last=get(url+'records',select=fields,order_by='date desc',limit=5).json()['results'][0]['date']
    start=datetime.fromisoformat(last).date()-timedelta(days=13)
    raw=get(url+'exports/csv',select=fields,where=f"date>=date'{start}'").content.decode('utf-8-sig')
    times=defaultdict(lambda:defaultdict(int))
    for r in csv.DictReader(io.StringIO(raw),delimiter=';'):
        if not r['coordinates'] or not r['sum_counts']:continue
        p=project(5,*r['coordinates'].split(','))
        d=datetime.fromisoformat(r['date']).astimezone(ZoneInfo('Europe/Paris'))
        times[p][d]+=int(float(r['sum_counts']))
    for p,obs in times.items():
        bins=[[] for _ in range(48)]
        for d,count in obs.items():bins[d.hour+24*(d.weekday()>4)].append(count)
        yield p,0,(0,0),[min(65535,round(sum(v)/max(1,len(v)))) for v in bins]

def meters(tmp):
    api='https://data.sfgov.org/resource/'
    points=get(api+'8vzz-qzz9.json',**{'$select':'post_id,latitude,longitude','$limit':40000}).json()
    url=api+'imvp-dq3v.json'
    last=get(url,**{'$select':'max(session_start_dt)'}).json()[0]['max_session_start_dt']
    cutoff=datetime.fromisoformat(last).date()-timedelta(days=8)
    rows=get(url,**{'$select':'post_id,count(*)','$where':f"session_start_dt > '{cutoff}T00:00:00'",'$group':'post_id','$limit':40000}).json()
    sessions={v['post_id']:int(v['count']) for v in rows if 'post_id' in v}
    for r in points:
        if r.get('post_id') in sessions and r.get('latitude') and r.get('longitude'):
            yield project(6,r['latitude'],r['longitude']),sessions[r['post_id']],(0,0),[]

def taxis(tmp):
    zones=json.loads(Path(__file__).with_name('taxi_zones.json').read_text())
    api='https://data.cityofnewyork.us/resource/'
    dataset='irx2-vgm4'
    try:
        cat=get('https://api.us.socrata.com/api/catalog/v1',domains='data.cityofnewyork.us',q='Yellow Taxi Trip Data').json()
        choices=[(int(s['name'][:4]),s['id']) for r in cat['results'] if re.fullmatch(r'20\d\d Yellow Taxi Trip Data',(s:=r['resource'])['name'])]
        if choices:dataset=max(choices)[1]
    except Exception:pass
    url=api+dataset+'.json'
    end=datetime.fromisoformat(get(url,**{'$select':'max(tpep_pickup_datetime) as t','$where':f"tpep_pickup_datetime < '{datetime.now().date()}'"}).json()[0]['t']).date()
    start=end-timedelta(days=7)
    key='pulocationid,dolocationid,date_extract_hh(tpep_pickup_datetime)'
    rows=get(url,**{'$select':key+' as hr,count(*) as n','$group':key,'$where':f"tpep_pickup_datetime >= '{start}' and tpep_pickup_datetime < '{end}'",'$limit':50000,'$order':'n desc'}).json()
    trips=defaultdict(lambda:[0]*24)
    for r in rows:
        a,b=r.get('pulocationid'),r.get('dolocationid')
        if a in zones and b in zones:trips[a,b][int(r['hr'])]+=int(r['n'])
    for (a,b),v in trips.items():yield project(7,*zones[a]),int(a),project(7,*zones[b]),v

def london(tmp):
    def clean(s):
        return re.sub('[^a-z0-9]','',re.sub(r' (?:London Underground|Underground|Rail|DLR|London Overground|Elizabeth line|Overground|Tube|National Rail)? ?Station$','',s,flags=re.I).lower().replace('&','and'))
    url='https://api.tfl.gov.uk/StopPoint/Mode/tube,dlr,elizabeth-line,overground'
    stop=get(url).json()
    pos={clean(s['commonName']):project(8,s['lat'],s['lon']) for s in stop['stopPoints']}
    people=defaultdict(lambda:[0]*480)
    root='https://crowding.data.tfl.gov.uk/NUMBAT/'
    year=2025
    if not (tmp/'MON').exists():
        for y in range(datetime.now().year,2025,-1):
            if requests.head(root+f'NUMBAT%20{y}/NBT{y%100}MON_Outputs.xlsx',timeout=20).ok:
                year=y;break
    for j,tag in enumerate(('MON','TWT','FRI','SAT','SUN')):
        raw=(tmp/tag).read_bytes() if (tmp/tag).exists() else get(root+f'NUMBAT%20{year}/NBT{year%100}{tag}_Outputs.xlsx').content
        with zipfile.ZipFile(io.BytesIO(raw)) as f:
            ss=[''.join(v.itertext()) for v in ET.fromstring(f.read('xl/sharedStrings.xml'))]
            for k in [6,7]:
                sheet=ET.fromstring(f.read(f'xl/worksheets/sheet{k}.xml')).find('{*}sheetData')
                for row in sheet[3:]:
                    if len(row)<12 or row[2].get('t')!='s':continue
                    p=pos.get(clean(ss[int(row[2].findtext('{*}v'))]))
                    if p is None:continue
                    for h,v in enumerate(row[11:107]):
                        if v.get('t')=='s':continue
                        people[p][96*j+(h+20)%96]+=max(0,round(float(v.findtext('{*}v') or 0)))
    for p,v in people.items():
        if all(sum(v[j:j+96]) for j in range(0,480,96)):yield p,0,(0,0),v

def sections(tmp):
    rows=get('https://opendata-ajuntament.barcelona.cat/data/api/3/action/datastore_search',resource_id='c97072a3-3619-4547-84dd-f1999d2a3fec',limit=5000).json()['result']['records']
    parts=defaultdict(list)
    for r in rows:parts[int(r['Tram'])].append((int(r['Tram_Components']),project(10,r['Latitud'],r['Longitud'])))
    for k,v in parts.items():
        v.sort()
        for a,b in zip(v,v[1:]):yield a[1],k,b[1],[]

functions={5:paris,6:meters,7:taxis,8:london,10:sections}
def generate(i,tmp):
    records=[]
    for (x,z),k,(a,b),values in functions[i](tmp):
        if not (-200<x<8380 and -200<z<8380):continue
        records.append(struct.pack('<ffiffi',x,z,k,a,b,len(values))+struct.pack('<%dH'%len(values),*values))
    print('Profile',i,len(records),flush=True)
    if len(records)<{5:20,6:500,7:200,8:25,10:200}[i]:raise ValueError('Insufficient coverage')
    return b'PRF1'+struct.pack('<I',len(records))+b''.join(records)
if __name__=='__main__':
    from concurrent.futures import ThreadPoolExecutor
    import sys
    def run(i):(out/f'Profile{i}.bin').write_bytes(generate(i,cache/'CityLife'))
    with ThreadPoolExecutor(5) as pool:
        for job in [pool.submit(run,i) for i in (list(map(int,sys.argv[1:])) or functions)]:
            try:job.result()
            except Exception:
                import traceback
                traceback.print_exc()
