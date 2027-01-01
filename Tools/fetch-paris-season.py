"""Populate missing season exports, preserving frozen snapshots and rolling sources."""
from pathlib import Path
import concurrent.futures,datetime as dt,json,sys
import requests
sys.path.insert(0,str(Path(__file__).resolve().parent/'Maps'))
import paris_events
from paris_season import CACHE,PARIS,fixtures,shift
CACHE.mkdir(parents=True,exist_ok=True)
city='https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/'
idf='https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/'
def fetch(key,url,**params):
    f=CACHE/key
    if f.exists():return
    r=requests.get(url,params=params,timeout=90)
    r.raise_for_status()
    if key not in ('psg','next','met') and not r.json():return
    if key=='met' and not r.text.startswith('station,valid,vsby'):raise ValueError('Missing Orly observations')
    f.write_bytes(r.content)
for key,season in [('psg','2025-26'),('next','2026-27')]:
    fetch(key,'https://www.psg.fr/en/mens-football/fixtures/season/'+season)
events={}
for key in ('psg','next'):
    for row in paris_events.psg((CACHE/key).read_text()):
        t=dt.datetime.fromtimestamp(row['at'],PARIS)
        day=str(t.date())
        if '2025-12-01'<=day<'2026-12-19' and day!='2026-05-30':
            events[day]=[t.hour*60+t.minute,row['text']]
if not (CACHE/'games').exists():
    assert len(events)>=23
    (CACHE/'games').write_text(json.dumps(events))
fetch('works',city+'circulation_evenement/exports/json')
fetch('wx','https://archive-api.open-meteo.com/v1/archive',latitude=48.85,longitude=2.3,start_date='2025-12-01',
      end_date='2026-12-20',hourly='precipitation,temperature_2m,wind_speed_10m',timezone='Europe/Paris')
fetch('met','https://mesonet.agron.iastate.edu/cgi-bin/request/asos.py',station='LFPO',data=['vsby','tmpc','sknt'],
      year1=2026,month1=4,day1=1,year2=2026,month2=7,day2=1,tz='Etc/UTC',format='onlycomma')
fields='id_groupoflines,libelle_ligne,code_stif_trns,code_stif_res,code_stif_ligne'
fetch('codes',idf+'validations-reseau-surface-nombre-validations-par-jour-2eme-trimestre/exports/json',
      select=fields+',min(jour) as first,max(jour) as last',group_by=fields)
def roads(day):
    for key,start in [('day'+day,day),(day,shift(day,1))]:
        fetch(key,city+'comptages-routiers-permanents/exports/json',
              where=f"within_distance(geo_point_2d,geom'POINT(2.272 48.8467)',1200m) and t_1h >=date'{start}' and t_1h <date'{shift(start,1)}'",
              select='iu_ac,t_1h,q,k,etat_barre',timezone='Europe/Paris')
days=sorted({shift(day,i) for day in fixtures() for i in (-14,-7,0,7,14)})
with concurrent.futures.ThreadPoolExecutor(3) as pool:list(pool.map(roads,days))
