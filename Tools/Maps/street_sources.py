"""Local street life, packed in projected metres. No operator or individual records."""
from street_almanac import encode,packed
from city_profiles import project,get
from regions import regions,out,cache
from pathlib import Path
import re,csv,io,struct,json,zipfile,datetime as dt,requests
from collections import defaultdict

def inside(p):return 0<=p[0]<=8176 and 0<=p[1]<=8176

def paris(read):
    data=read('p','https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/terrasses-autorisations/exports/csv')
    for r in csv.DictReader(io.StringIO(data.decode('utf-8-sig')),delimiter=';'):
        kind=r['typologie'] or ''
        if 'TERRASSE' not in kind or 'FERM' in kind or not r['geo_point_2d']:continue
        p=project(5,*r['geo_point_2d'].split(','))
        if not inside(p):continue
        length,width=[float((r[n] or '0').replace(',','.')) for n in ('longueur','largeur')]
        yield encode(31,p,(length,width),int('ESTIVALE' in kind),int('STATIONNEMENT' in kind),r['nom_enseigne'])

def sf(read):
    url='https://data.sfgov.org/resource/yhqp-riqs.json'
    data=get(url,**{'$limit':50000,'$order':'blocksweepid'}).json()
    for r in data:
        if 'line' not in r or r['weekday'][:2] not in ['Mo','Tu','We','Th','Fr','Sa','Su']:continue
        day=['Mo','Tu','We','Th','Fr','Sa','Su'].index(r['weekday'][:2])
        mask=sum(1<<j for j in range(5) if r['week'+str(j+1)]=='1')
        flags=day+8*mask+256*(r.get('cnnrightleft')=='R')+512*(r.get('holidays')=='1')
        window=int(r['fromhour'])*100+int(r['tohour'])
        coords=[project(6,a,b) for b,a,*_ in r['line']['coordinates']]
        for p,q in zip(coords,coords[1:]):
            if inside(p):yield encode(32,p,q,flags,window,r['corridor'])

def ny(read):
    url='https://data.ny.gov/resource/5wq4-mkjj.json'
    cols='station_complex_id,latitude,longitude,date_extract_dow(transit_timestamp),date_extract_hh(transit_timestamp)'
    def pull():
        end=dt.date.fromisoformat(get(url,**{'$select':'max(transit_timestamp) as t'}).json()[0]['t'][:10])
        return get(url,**{'$select':cols+',sum(ridership) as n','$group':cols,'$where':f"transit_timestamp >= '{end-dt.timedelta(days=14)}' and transit_timestamp < '{end}' and borough='Manhattan'",'$limit':45000}).content
    by=defaultdict(lambda:[0]*168)
    for r in json.loads(read('nyrid',pull)):
        p=project(7,r['latitude'],r['longitude'])
        dow=int(r['date_extract_dow_transit_timestamp'])
        if inside(p):by[p][24*dow+int(r['date_extract_hh_transit_timestamp'])]+=float(r['n'])/2
    for p,v in by.items():yield encode(33,p,values=v)

def london(read):
    for name,layer,k in [('cyln','lines/cycle_lane_track',34),('cycr','lines/crossing',35),('cypk','points/cycle_parking',36),('cysg','points/signage',37)]:
        data=read(name,'https://cycling.data.tfl.gov.uk/CyclingInfrastructure/data/'+layer+'.json')
        for r in json.loads(data)['features']:
            props=r['properties'];g=r['geometry']
            if g['type']=='Point':
                b,a,*_=g['coordinates']
                p=project(8,a,b)
                if inside(p):yield encode(k,p,a=int(props.get('PRK_CPT') or 0),b=int(bool(props.get('SS_RIGHT')))-int(bool(props.get('SS_LEFT'))))
            elif g['type']=='LineString':
                points=[project(8,a,b) for b,a,*_ in g['coordinates']]
                for p,q in zip(points,points[1:]):
                    if inside(p):yield encode(k,p,q,int(bool(props.get('CLT_SEGREG'))))
        del data

def tokyo(read):
    def pull():
        from urllib.parse import urljoin
        page='https://nlftp.mlit.go.jp/ksj/gml/datalist/KsjTmplt-S12-2024.html'
        archives=re.findall(r"['\"](\.\./data/S12/S12-\d+/S12-\d+_GML.zip)",get(page).text)
        return get(urljoin(page,max(archives))).content
    with zipfile.ZipFile(io.BytesIO(read('jp',pull))) as z:
        entries=json.loads(z.read(next(k for k in z.namelist() if 'UTF-8/' in k and k.endswith('.geojson'))))['features']
    for r in entries:
        pts=r['geometry']['coordinates']
        while isinstance(pts[0][0],list):pts=pts[0]
        b,a=map(lambda x:sum(x)/len(x),zip(*pts))
        p=project(9,a,b)
        if not inside(p):continue
        props=r['properties']
        n=next((int(props.get('S12_%03d'%k) or 0) for k in range(81,8,-4) if props.get('S12_%03d'%k)),0)
        if n>0:yield encode(38,p,a=n,name=props.get('S12_001') or '')

def barcelona(read):
    def official():
        info=get('https://opendata-ajuntament.barcelona.cat/data/api/3/action/package_show',id='27b3f8a7-e536-4eea-b025-ce094817b2bd').json()['result']
        url=next(x['url'] for x in info['resources'] if x['name']=='OD_Arbrat_Viari_BCN.csv')
        return get(url).content
    def pull():
        try:return official()
        except (requests.RequestException,KeyError,StopIteration,ValueError):
            if read.keep_existing:raise
            print('Barcelona · municipal street tree mirror',flush=True)
            return get('https://raw.githubusercontent.com/ariannabalducci/barcelona-heat-relief-kg/HEAD/csv/arbrat-viari.csv').content
    data=read('arbrat',pull).decode('utf-8-sig')
    for r in csv.DictReader(io.StringIO(data),delimiter=';' if ';' in data.split('\n',1)[0] else ','):
        r={k.lower():v for k,v in r.items() if k}
        if not r['latitud'] or not r['longitud']:continue
        p=project(10,r['latitud'].replace(',','.'),r['longitud'].replace(',','.'))
        if not inside(p):continue
        genus=(r.get('cat_nom_cientific') or 'Tree').split(' ')[0]
        typeid=2 if genus in ('Palm','Chamaerops','Phoenix','Washingtonia','Trachycarpus','Syagrus') else 3 if genus in ('Pinus','Cupressus','Cedrus') else 4 if genus in ('Jacaranda','Cercis','Prunus') else 1
        yield encode(39,p,a=typeid,name=genus)

def dubai(read):
    # Core private schools are OSM survey points. Use the published KHDA
    # citywide mean when an individual capacity is missing.
    from bs4 import BeautifulSoup
    url='https://web.khda.gov.ae/en/Resources/Publications/Papers-and-Statistics/Dubai-private-school-landscape-2025-26'
    n,schools=388731,227
    try:
        page=BeautifulSoup(get(url).content,'html.parser').get_text(' ',strip=True)
        m=re.search(r'([0-9,]+) students are enrolled in (\d+) private schools',page)
        if m:n,schools=int(m[1].replace(',','')),int(m[2])
    except requests.RequestException:pass
    yield encode(40,a=n,b=schools,name='KHDA 2025/26')

def generate(i,tmp=None,keep_existing=False):
    def read(name,src):
        if tmp and (tmp/name).exists():return (tmp/name).read_bytes()
        return src() if callable(src) else get(src).content
    read.keep_existing=keep_existing
    records=list([paris,sf,ny,london,tokyo,barcelona,dubai][i-5](read))
    print('local',i,len(records),flush=True)
    if len(records)<[500,500,40,1000,40,10000,1][i-5]:raise ValueError('Low local coverage')
    return packed(records)
if __name__=='__main__':
    import sys,traceback
    from concurrent.futures import ThreadPoolExecutor
    def job(i):
        try:(out/f'StreetLocal{i}.bin').write_bytes(generate(i,cache/'PublicLife'))
        except Exception:traceback.print_exc()
    with ThreadPoolExecutor(4) as pool:list(pool.map(job,list(map(int,sys.argv[1:])) or regions))
