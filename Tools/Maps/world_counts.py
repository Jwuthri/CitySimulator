"""Historical road count anchors. London DfT AADF and Manhattan DOT 15-minute counts."""
import csv
import io
import json
import math
import re
import zipfile
from pathlib import Path

import requests
from regions import config,mercator

LONDON='https://storage.googleapis.com/dft-statistics/road-traffic/downloads/data-gov-uk/dft_traffic_counts_aadf.zip'
NYC='https://data.cityofnewyork.us/resource/7ym2-wayt.json'
NY_PARAMS={'$select':'street,wktgeom,hh,avg(vol),count(*)',
           '$where':"boro='Manhattan' AND yr>=2022 AND yr<=2025",
           '$group':'street,wktgeom,hh','$limit':50000}


def degrees(easting,northing):
    """Inverse Lambert conformal conic, NAD83 / New York Long Island (EPSG:2263)."""
    unit=1200/3937
    e=math.sqrt(2/298.257222101-1/298.257222101**2)
    def t(a):
        return math.tan(math.pi/4-a/2)/((1-e*math.sin(a))/(1+e*math.sin(a)))**(e/2)
    def m(a):
        return math.cos(a)/math.sqrt(1-(e*math.sin(a))**2)
    a,b,origin=map(math.radians,[41+2/60,40+40/60,40+10/60])
    n=math.log(m(a)/m(b))/math.log(t(a)/t(b))
    k=6378137*m(a)/(n*t(a)**n)
    x,y=(easting-984250)*unit,k*t(origin)**n-northing*unit
    tau=(math.hypot(x,y)/k)**(1/n)
    lat=origin
    for _ in range(7):
        lat=math.pi/2-2*math.atan(tau*((1-e*math.sin(lat))/(1+e*math.sin(lat)))**(e/2))
    return math.degrees(lat),math.degrees(math.atan2(x,y)/n)-74


def counts(world,root,out,download=True):
    if world not in (7,8):return
    unit,x,y,_=config(world)
    def point(lat,lon):
        u,v=mercator(lat,lon)
        return round(4088+(u-x)*unit),round(4088+(y-v)*unit)
    rows={}
    path=root/('nyvol' if world==7 else 'londonvol')
    if download or not path.exists():
        r=requests.get(NYC if world==7 else LONDON,params=NY_PARAMS if world==7 else {},timeout=100)
        r.raise_for_status()
        path.write_bytes(r.content)
    if world==7:
        for item in json.loads(path.read_bytes()):
            values=re.findall(r'[-0-9.]+',item.get('wktgeom',''))
            if len(values)!=2:continue
            a,b=point(*degrees(*map(float,values)))
            if min(a,b)<0 or max(a,b)>8176:continue
            row=rows.setdefault((a,b),dict(x=a,z=b,name=item['street'],hours=[0]*24))
            row['hours'][int(item['hh'])]=round(float(item['avg_vol'])*4)
        source='NYC DOT · 2022–25'
    else:
        with zipfile.ZipFile(path) as z:
            with z.open('dft_traffic_counts_aadf.csv') as raw:
                last=0
                for item in csv.DictReader(io.TextIOWrapper(raw,encoding='utf-8-sig')):
                    if item['region_name']!='London' or not item['latitude'] or not item['longitude']:continue
                    year=int(item['year'])
                    if year<last:continue
                    a,b=point(float(item['latitude']),float(item['longitude']))
                    if min(a,b)<0 or max(a,b)>8176:continue
                    if year>last:rows.clear();last=year
                    rows[item['count_point_id']]=dict(x=a,z=b,name=item['road_name'] or 'Local road',
                                                      daily=int(float(item['all_motor_vehicles'])))
        source=f'DfT · {last} annual average'
    if len(rows)<10:raise ValueError('Incomplete count coverage')
    print(source,len(rows),flush=True)
    (out/f'Counts{world}.json').write_text(json.dumps(dict(source=source,sites=list(rows.values()))))


if __name__=='__main__':
    root=Path('Build/inputs/World')
    root.mkdir(exist_ok=True,parents=True)
    for i in [7,8]:counts(i,root,Path('Assets/StreamingAssets/Regions'))
