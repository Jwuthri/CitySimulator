"""Regional observations for Live cities. Each adapter keeps only public display fields."""
import math,csv,json,io,zipfile,sys,struct,datetime as dt
from xml.etree import ElementTree as ET
from concurrent.futures import ThreadPoolExecutor
from city_profiles import project
from detail_osm import number
from street_almanac import packed,encode
from street_sources import inside
from regions import cache,out,regions
import requests
def data(key,url,folder=None):
    if folder and (folder/key).exists():return (folder/key).read_bytes()
    r=requests.get(url,timeout=(10,105))
    r.raise_for_status()
    return r.content
def runways(i,folder=None):
    raw=data('air','https://ourairports.com/data/runways.csv',folder)
    rows=[]
    for r in csv.DictReader(io.StringIO(raw.decode('utf-8-sig'))):
        if r['closed']=='1' or number(r['length_ft'])<2600:continue
        try:
            a,b=[project(i,r[h+'_latitude_deg'],r[h+'_longitude_deg']) for h in ['le','he']]
        except (ValueError,TypeError):continue
        if math.dist(a,(4088,4088))>95000 or not 650<math.dist(a,b)<6000:continue
        rows.append(encode(48,a,b,number(r['le_elevation_ft'])*.3048,number(r['he_elevation_ft'])*.3048,
                    r['airport_ident']+' '+r['le_ident']+'/'+r['he_ident']))
    if not rows:raise ValueError('No runways')
    print('runways',i,len(rows),flush=True)
    return packed(rows)

def city(i,read):
    if i==5:
        raw=read('pall','https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/eclairage-public/exports/csv?select=x_wgs84,y_wgs84,support_hauteur,lampe_temperature_couleur,lampe_flux,lib_regime,lib_ouvrag,voie_categorie')
        used=set()
        for r in csv.DictReader(io.StringIO(raw.decode('utf-8-sig')),delimiter=';'):
            if 'SOUTERRAIN' in r['voie_categorie'] or not r['x_wgs84'] or not r['y_wgs84']:continue
            p=project(i,r['y_wgs84'],r['x_wgs84'])
            if not inside(p) or p in used:continue
            used.add(p)
            mode=r['lib_regime']
            yield encode(50,p,a=round(number(r['support_hauteur'])*10),b=number(r['lampe_temperature_couleur']),
                         values=[number(r['lampe_flux']),1 if '24/24' in mode else 2 if 'JOUR' in mode or 'SOLEIL' in mode else 0])
    if i==6:
        raw=read('sf1','https://data.sfgov.org/resource/tkzw-k3nq.csv?$select=latitude,longitude,species,mapdbh,treeid&$where=latitude%20between%2037.747%20and%2037.822%20and%20longitude%20between%20-122.459%20and%20-122.364&$limit=100000')
        for r in csv.DictReader(io.StringIO(raw.decode('utf-8-sig'))):
            if not r['latitude'] or not r['longitude']:continue
            p=project(i,r['latitude'],r['longitude'])
            name=r['species'].split(' ::')[0]
            if not inside(p) or not name or 'vacant' in name.lower():continue
            genus=name.split()[0]
            typ=2 if genus in ('Phoenix','Washingtonia','Trachycarpus','Syagrus') else 3 if genus in ('Pinus','Cupressus','Sequoia') else 4 if genus in ('Prunus','Jacaranda','Cercis','Magnolia') else 1
            yield encode(51,p,a=typ,b=number(r['mapdbh']),name=name[:42])
    if i==7:
        import mapbox_earcut as ear,numpy as np
        from shapely.geometry import shape,box
        from city_survey import box as bbox
        a,b,c,d=map(float,bbox(i)[1:-1].split(','))
        limits=box(b,a,d,c)
        raw=read('nyall',"https://data.cityofnewyork.us/resource/52n9-sdep.json?$select=the_geom&$where=intersects(the_geom,%27POLYGON((-74.035%2040.71,-73.937%2040.71,-73.937%2040.784,-74.035%2040.784,-74.035%2040.71))%27)&$limit=50000")
        for r in json.loads(raw):
            g=shape(r['the_geom']).buffer(0).intersection(limits).simplify(.0000015)
            for poly in getattr(g,'geoms',[g]):
                if poly.is_empty or poly.geom_type!='Polygon':continue
                pts=[];ends=[]
                for ring in [poly.exterior,*poly.interiors]:
                    pts.extend(project(7,lat,lon) for lon,lat,*_ in list(ring.coords)[:-1]);ends.append(len(pts))
                if not 3<=len(pts)<9000:continue
                triangles=ear.triangulate_float32(np.array(pts,dtype='f4'),np.array(ends,dtype='u4'))
                if len(triangles):
                    coords=[v*8 for p in pts for v in p]
                    yield encode(52,pts[0],a=len(pts),b=ends[0],values=coords+triangles.tolist())
    if i==8:
        url='https://data.london.gov.uk/download/2rj5o/e2b/GLA_Cultural_Infrastructure_Map_data_2026.xlsx'
        with zipfile.ZipFile(io.BytesIO(read('lda',url))) as z:
            strings=[''.join(e.itertext()) for e in ET.fromstring(z.read('xl/sharedStrings.xml'))]
            sheet=ET.fromstring(z.read('xl/worksheets/sheet1.xml'))
            for row in sheet.findall('.//{*}row')[1:]:
                values={}
                for cell in row.findall('{*}c'):
                    v=cell.findtext('{*}v')
                    if v:values[cell.attrib['r'][0]]=strings[int(v)] if cell.get('t')=='s' else v
                if not all(k in values for k in 'AIJ'):continue
                try:p=project(i,values['I'],values['J'])
                except ValueError:continue
                kind=values.get('K','')
                if inside(p):yield encode(53,p,a=int(any(s in kind.lower() for s in ['theatre','music','cinema','night','dance'])),name=values['A'][:45])
    if i==9:
        url='https://raw.githubusercontent.com/shiwaku/mlit-tokyo-indoor-3dmap-on-maplibre/main/geojson/'
        for key,name in [('tokgeo','Tokyo_Link'),('tokB1','JRTokyoSta_B1_Space'),('tokB2','MaruTokyo_B1_Space')]:
            for r in json.loads(read(key,url+name+'.3d.geojson'))['features']:
                g=r['geometry']
                if not g:continue
                pts=g['coordinates']
                if g['type']=='Polygon':pts=pts[0]
                if g['type'] not in ['LineString','Polygon']:continue
                path=[project(i,a,b) for b,a,*_ in pts]
                for p,q in zip(path,path[1:]):
                    if inside(p) and math.dist(p,q)>.25:
                        yield encode(54,p,q,-1 if key!='tokgeo' else 0,int(key!='tokgeo'),r['properties'].get('name') or '')
    if i==10:
        for r in beaches(read):yield encode(55,project(i,r['lat'],r['lon']),name=r['text'])
    if i==11:
        raw=read('projects','https://raw.githubusercontent.com/datadubai/dubai-real-estate-dld/main/data/projects.csv')
        for r in csv.DictReader(io.StringIO(raw.decode('utf-8-sig'))):
            if not r['lat'] or not r['lng'] or r['status']=='Cancelled':continue
            p=project(i,r['lat'],r['lng'])
            if inside(p):yield encode(56,p,a=number(r['completion']),b=int(r['status']=='Active'),name=r['name'])
def beaches(read=data):
    url="https://analisi.transparenciacatalunya.cat/resource/4baz-cjv2.json?$where=municipi_municipi=%27Barcelona%27&$order=:id%20DESC&$limit=1500"
    last={}
    from zoneinfo import ZoneInfo
    for r in json.loads(read('beach',url)):
        try:
            date=dt.datetime.strptime(r['estat_data'][:19],'%d/%m/%YT%H:%M:%S').replace(tzinfo=dt.timezone.utc)
            t=int(date.timestamp());name=r['platja']
            if t<=last.get(name,{}).get('at',0):continue
            last[name]=dict(at=t,lat=float(r['coordenada_x']),lon=float(r['coordenada_y']),text=name,
                source=r.get('estat_estatmar',''),value={'verda':1,'groga':2,'vermella':3}.get(r.get('estat_bandera'),0),
                day=int(r.get('estat_meduses') in ['CERT','SI']))
        except (KeyError,ValueError):continue
    return list(last.values())
def generate(i,folder=None):
    rows=list(city(i,lambda k,url:data(k,url,folder)))
    print('locale',i,len(rows),flush=True)
    if len(rows)<[5000,10000,1000,100,1000,4,5][i-5]:raise ValueError('Incomplete local data')
    return packed(rows)
if __name__=='__main__':
    def job(i):
        for fn,key in [(runways,'Runways'),(generate,'Locale')]:
            try:(out/f'{key}{i}.bin').write_bytes(fn(i,cache/'CityDetail'))
            except Exception:
                import traceback;traceback.print_exc()
    with ThreadPoolExecutor(3) as pool:list(pool.map(job,list(map(int,sys.argv[1:])) or regions))
