"""Build typical hourly station entry estimates for central Paris, Licence Ouverte 2.0."""
import collections
import datetime as dt
import json
import re
from pathlib import Path
from zoneinfo import ZoneInfo
import requests

BASE="https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/"
SCHOOL="https://data.education.gouv.fr/api/explore/v2.1/catalog/datasets/fr-en-calendrier-scolaire/exports/json"
HOLIDAYS="https://calendrier.api.gouv.fr/jours-feries/metropole.json"
PREFIX="validations-reseau-ferre-"
TYPES=["JOHV","JOVS","SAHV","SAVS","DIJFP"]


def download(url, **params):
    response=requests.get(url,params=params,timeout=100)
    response.raise_for_status()
    return response.json()


def edition():
    # Match by quarter and year. The two tables do not always rotate together.
    data=download(BASE.rstrip('/'),limit=100,where="dataset_id like 'validations-reseau-ferre*'")
    tables={}
    for item in data["results"]:
        name=item["dataset_id"]
        title=item["metas"]["default"]["title"]
        year=re.search(r'20\d\d',title)
        if not year or not name.startswith(PREFIX) or not item['has_records']:
            continue
        key=(int(year[0]),int(name.split('-')[-2][0]))
        tables.setdefault(key,{})["hourly" if "profils-horaires" in name else "daily"]=name
    return max((k,v) for k,v in tables.items() if len(v)==2)


def compile_profiles(work,out,today,cached=False):
    if cached:
        quarter=(2026,2)
    else:
        quarter,ids=edition()
        for key,name,fields in [('stations','emplacement-des-gares-idf','id_ref_zdc,nom_zdc,mode,geo_point_2d'),
                                ('daily',ids['daily'],'id_zdc,jour,sum(nb_vald) as entries'),
                                ('hourly',ids['hourly'],'id_zdc,cat_jour,trnc_horr_60,pourcentage_validations,code_stif_trns,code_stif_arret')]:
            options={'group_by':'id_zdc,jour'} if key=='daily' else {}
            records=download(BASE+name+'/exports/json',select=fields,**options)
            (work/(key+'.json')).write_text(json.dumps(records))
    def read(key):
        return json.loads((work/(key+'.json')).read_bytes())
    public=set(download(HOLIDAYS))
    vacation=set()
    for row in download(SCHOOL,where="location='Paris' and end_date>=date'%d-01-01'"%quarter[0]):
        if 'vacances' not in row['description'].lower():
            continue
        def day(k):
            return dt.datetime.fromisoformat(row[k]).astimezone(ZoneInfo('Europe/Paris')).date()
        start,stop=day('start_date'),day('end_date')
        vacation.update(str(start+dt.timedelta(days=i)) for i in range((stop-start).days))
    def category(iso):
        d=dt.date.fromisoformat(iso)
        return 4 if d.weekday()==6 or iso in public else (2 if d.weekday()==5 else 0)+int(iso in vacation)
    daily=collections.defaultdict(list)
    stations=collections.defaultdict(list)
    profile=collections.defaultdict(lambda:[0.0]*24)
    for s in read('stations'):
        if s['mode'] in ['METRO','RER','TRAIN'] and s['geo_point_2d']:
            stations[s['id_ref_zdc']].append(s)
    for row in read('daily'):
        if row['entries'] and row['id_zdc'] in stations:
            daily[row['id_zdc'],category(row['jour'][:10])].append(row['entries'])
    for row in read('hourly'):
        hour=row['trnc_horr_60']
        if row['cat_jour'] in TYPES and hour and 'H' in hour and row['pourcentage_validations']:
            profile[row['id_zdc'],TYPES.index(row['cat_jour'])][int(hour.split('H')[0])]+=row['pourcentage_validations']
    points=[]
    for key,stops in stations.items():
        lat,lon=(sum(s['geo_point_2d'][axis] for s in stops)/len(stops) for axis in ('lat','lon'))
        if not (48.72<lat<49 and 2.12<lon<2.55):
            continue
        hours=[]
        for c in range(5):
            days=daily[key,c] or daily[key,c^1 if c<4 else 2] or daily[key,0]
            shares=profile[key,c]
            if not sum(shares):
                shares=profile[key,0]
            if not days or not sum(shares):
                break
            hours.extend(round(sum(days)/len(days)*value/sum(shares)) for value in shares)
        if len(hours)==120 and max(hours)>0:
            points.append(dict(name=stops[0]['nom_zdc'],lat=lat,lon=lon,hours=hours))
    if len(points)<240 or len(vacation)<10:
        raise ValueError("Insufficient station coverage")
    label=f"{quarter[0]} Q{quarter[1]}"
    data=dict(edition=label,stations=points,holidays=sorted(public),vacation=sorted(vacation))
    (out/'ParisFootfall.json').write_text(json.dumps(data,ensure_ascii=False,separators=(',',':'))+'\n')
    print(label,len(points),'stations',max(max(s['hours']) for s in points),'peak hourly entries')
    return label


if __name__=='__main__':
    root=Path(__file__).resolve().parents[2]
    work=root/'Build/inputs/ParisHistory'
    work.mkdir(exist_ok=True,parents=True)
    compile_profiles(work,root/'Assets/StreamingAssets/Regions',dt.date.today())
