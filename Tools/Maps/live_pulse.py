"""Short-lived Live Cities refresh, independent of the timetable/map updater."""
import datetime as dt
import json, os, re, time, math, tempfile
from zoneinfo import ZoneInfo
from concurrent.futures import ThreadPoolExecutor
import requests
from regions import regions
import paris_events
import paris_health

UTC=dt.timezone.utc
ZONES=['Europe/Paris','America/Los_Angeles','America/New_York','Europe/London','Asia/Tokyo','Europe/Madrid','Asia/Dubai']
def request(url,**params):
    r=requests.get(url,params=params,timeout=(6,35 if "environment.data.gov.uk" in url else 15),headers={'User-Agent':'Tidehaven local map viewer/1.0'})
    r.raise_for_status()
    return r
def get(url,**params):return request(url,**params).json()
def stamp(value):return int(dt.datetime.fromisoformat(value).timestamp())
def now():return int(time.time())
def near(i,a,b):
    _,lat,lon,*_=regions[i]
    return abs(a-lat)<.0366 and abs(b-lon)*math.cos(math.radians(lat))<.0366
def air(i):
    _,a,b,*_=regions[i]
    h=get('https://air-quality-api.open-meteo.com/v1/air-quality',latitude=a,longitude=b,
          hourly='pm2_5,pm10,dust,aerosol_optical_depth',past_days=7,forecast_days=2,timeformat='unixtime')['hourly']
    return dict(source='CAMS · Open-Meteo',rows=[dict(at=t,value=p,dust=d or 0,optical=o or 0,coarse=c or 0)
            for t,p,c,d,o in zip(*(h[k] for k in ('time','pm2_5','pm10','dust','aerosol_optical_depth'))) if p is not None and 0<=p<3000])
def sunlight(i):
    _,lat,lon,*_=regions[i]
    keys=['cloud_cover_low','cloud_cover_mid','cloud_cover_high','direct_radiation','diffuse_radiation','wind_gusts_10m']
    h=get('https://api.open-meteo.com/v1/forecast',latitude=lat,longitude=lon,hourly=','.join(keys),
          past_days=7,forecast_days=2,timeformat='unixtime')['hourly']
    rows=[dict(at=t,low=l,mid=m,high=u,direct=d,diffuse=f,gust=g)
          for t,l,m,u,d,f,g in zip(h['time'],*(h[k] for k in keys)) if None not in (l,m,u,d,f,g)]
    return dict(source='Open-Meteo',rows=rows)

def swell(i):
    # Representative open water, not a prediction inside a harbour or river.
    pos={6:(37.77,-122.53),7:(40.55,-73.98),9:(35.49,139.86),10:(41.36,2.26),11:(25.25,55.20)}
    if i not in pos:return None
    lat,lon=pos[i]
    keys=['wave_height','wave_direction','wave_period','ocean_current_velocity','ocean_current_direction','swell_wave_height']
    h=get('https://marine-api.open-meteo.com/v1/marine',latitude=lat,longitude=lon,hourly=','.join(keys),
        past_days=7,forecast_days=2,timeformat='unixtime')['hourly']
    return dict(source='Open-Meteo Marine',rows=[dict(at=t,value=v,direction=d,period=p,current=(c or 0)/3.6,
                heading=y or 0,swell=s or 0) for t,v,d,p,c,y,s in zip(h['time'],*(h[k] for k in keys))
                if None not in (v,d,p) and 0<=v<30 and 0<p<50])
def strand(i):
    from detail_local import beaches
    return dict(source='Generalitat de Catalunya',rows=sorted(beaches(),key=lambda r:r['at']))
def water(i):
    if i==5:
        src='Austerlitz · gauge'
        data=get('https://hubeau.eaufrance.fr/api/v2/hydrometrie/observations_tr',code_entite='F700000103',
                 grandeur_hydro='H',sort='desc',size=2200,fields='date_obs,resultat_obs')['data']
        values=[(stamp(x['date_obs']),x['resultat_obs']/1000) for x in data if x.get('resultat_obs') is not None]
    elif i in (6,7):
        src='NOAA · MSL'
        data=get('https://api.tidesandcurrents.noaa.gov/api/prod/datagetter',station=9414290 if i==6 else 8518750,
                 product='water_level',range=192,datum='MSL',time_zone='gmt',units='metric',format='json')['data']
        values=[(stamp(q['t']+'+00:00'),float(q['v'])) for q in data if q['v']]
    elif i==8:
        src='Tower Pier · AOD'
        data=get('https://environment.data.gov.uk/flood-monitoring/id/measures/0007-level-tidal_level-i-15_min-mAOD/readings?_sorted&_limit=800')['items']
        values=[(stamp(x['dateTime']),x['value']) for x in data if isinstance(x['value'],(int,float))]
    else:
        src='Sea model · MSL'
        a,b={9:(35.49,139.86),10:(41.36,2.26),11:(25.25,55.2)}[i]
        h=get('https://marine-api.open-meteo.com/v1/marine',latitude=a,longitude=b,
              hourly='sea_level_height_msl',past_days=7,forecast_days=2,timeformat='unixtime')['hourly']
        values=list(zip(h['time'],h['sea_level_height_msl']))
    return dict(source=src,rows=[dict(at=t,value=v) for t,v in sorted(values) if v is not None and -12<v<25 and t>=now()-8*86400])
def refresh(i,folder,name,func,seconds):
    path=folder/(name+'.json')
    try:
        if path.exists() and 0<=time.time()-path.stat().st_mtime<seconds:return
        if name=='flu':
            # Weekly source. Avoid hitting the API every 75 seconds on an
            # outage, while retaining the last good file and its true age.
            attempt=folder/'.flu-attempt'
            if attempt.exists() and 0<=time.time()-attempt.stat().st_mtime<3600:return
            attempt.touch()
        doc=func(i)
        if doc is None:return
        if name=='flu' and path.is_file() and path.stat().st_size<=4096:
            try:previous=json.loads(path.read_text()).get('observed',0)
            except (ValueError,AttributeError):previous=0
            if isinstance(previous,int) and doc['observed']<previous<=now()-6*86400:return
        if not doc.get('rows') and name not in ('service','civic','stadiums','idfm'):raise ValueError('empty')
        doc['received']=now()
        raw=json.dumps(doc,ensure_ascii=False,allow_nan=False,separators=(',',':'))
        with tempfile.NamedTemporaryFile('w',dir=folder,delete=False,encoding='utf-8') as f:f.write(raw)
        os.replace(f.name,path)
        print(i,name,len(doc.get('rows',[])),flush=True)
    except Exception as exc:print(i,name,type(exc).__name__,str(exc)[:85] if not isinstance(exc,requests.RequestException) else '',flush=True)
def paris_flu(i):
    return paris_health.weekly(i,get,now())

def paris_river_bulletin(i):
    # Only publish the dated, named reach. This is separate from the station
    # measurements and from any simulated flooding or evacuation.
    import xml.etree.ElementTree as ET
    from email.utils import parsedate_to_datetime
    raw=request('https://www.vigicrues.gouv.fr/territoire/rss?CdEntVigiCru=IF5').content
    if len(raw)>256000 or b'<!DOCTYPE' in raw.upper():raise ValueError('Invalid bulletin')
    for item in ET.fromstring(raw).findall('./channel/item'):
        m=re.fullmatch(r'Seine à Paris\s*:\s*(vert|jaune|orange|rouge)',item.findtext('title','').strip())
        if not m or '(IF5)' not in item.findtext('description',''):continue
        published=parsedate_to_datetime(item.findtext('pubDate',''))
        if published.tzinfo is None or published.timestamp()>now()+60:raise ValueError('Invalid publication time')
        t=int(published.timestamp())
        color=dict(vert='Green',jaune='Yellow',orange='Orange',rouge='Red')[m[1]]
        return dict(source='Vigicrues · Seine à Paris IF5',observed=t,rows=[dict(at=t,text=color)])
    raise ValueError('Missing Seine à Paris IF5 bulletin')

def paris_quarter_hour(i):
    data=get('https://api.open-meteo.com/v1/forecast',latitude=48.859,longitude=2.326,
             minutely_15='precipitation,temperature_2m',past_minutely_15=2,forecast_minutely_15=5,timeformat='unixtime')
    units=data['minutely_15_units']
    if units['precipitation']!='mm' or units['temperature_2m']!='°C':raise ValueError('Unexpected units')
    h=data['minutely_15']
    rows=[dict(at=t,value=mm,temperature=temp) for t,mm,temp in zip(h['time'],h['precipitation'],h['temperature_2m'],strict=True)
          if mm is not None and temp is not None and 0<=mm<=300 and -60<=temp<=60]
    if not any(0<=now()-r['at']<=900 for r in rows):raise ValueError('Missing current interval')
    return dict(source='Open-Meteo · Central Paris',rows=sorted(rows,key=lambda r:r['at']))

def barcelona(i):
    src='https://www.bcn.cat/transit/dades/dadestrams.dat'
    rows=[]
    zone=ZoneInfo('Europe/Madrid')
    for line in request(src).text.splitlines():
        parts=line.strip().split('#')
        if len(parts)<3 or not parts[0].isdigit() or parts[2] not in '123456':continue
        at=int(dt.datetime.strptime(parts[1],'%Y%m%d%H%M%S').replace(tzinfo=zone).timestamp())
        if -120<=now()-at<=1200:rows.append(dict(at=at,train=int(parts[0]),value=int(parts[2])))
    return dict(source='Ajuntament de Barcelona',rows=rows)

def run(i,folder):
    jobs=[('sunlight',sunlight,3600),('service',service,55),('agenda',events,10800),('atmosphere',air,10800),('level',water,600 if i<=8 else 3600)]
    if i==5:
        jobs.extend([('stadiums',paris_events.stadiums,21600),('civic',paris_events.civic,900),
                     ('idfm',paris_events.idfm,300),('vigilance',paris_river_bulletin,900),
                     ('localweather',paris_quarter_hour,900),('flu',paris_flu,paris_health.POLL)])
    if i in (6,7,9,10,11):jobs.append(('swell',swell,3600))
    if i==10:jobs.extend([('roadstate',barcelona,260),('beaches',strand,1800)])
    with ThreadPoolExecutor(4) as pool:
        tasks=[pool.submit(refresh,i,folder,*job) for job in jobs]
        for task in tasks:task.result()

# Typical recurring visitor windows, local civil time, Monday=0. Exceptions
# for individual holidays, repairs and cancellations are not predicted.
REGULAR={
 5:[('Marché Bastille',48.85604,2.37005,'36',420,810)],
 6:[('Ferry Plaza market',37.7955,-122.3937,'13',600,840),('Ferry Plaza market',37.7955,-122.3937,'5',480,840)],
 7:[('Union Square Greenmarket',40.7369,-73.9906,'0245',480,1080)],
 8:[('Borough Market',51.5055,-.091,'1234',600,1020),('Borough Market',51.5055,-.091,'5',540,1020),('Borough Market',51.5055,-.091,'6',600,960)],
 9:[('Tsukiji Outer Market',35.6651,139.7705,'01345',540,780)],
 10:[('Mercat dels Encants',41.4009,2.1859,'0245',540,1200)],
 11:[('Dubai Fountain',25.1958,55.275,'0123456',m,m+5) for m in range(1080,1381,30)]
}
def events(i):
    zone=ZoneInfo(ZONES[i-5])
    today=dt.datetime.now(zone).replace(hour=0,minute=0,second=0,microsecond=0)
    start=today-dt.timedelta(days=8);end=today+dt.timedelta(days=10)
    rows=[]
    def add(label,a,b,t,u,strength,source):
        if not ((near(i,a,b) or i==5 and abs(a-48.859)<.09 and abs(b-2.326)<.135) and start.timestamp()<=t<=end.timestamp() and 0<u-t<=16*3600):return
        rows.append(dict(text=' '.join(label.split())[:90],lat=a,lon=b,at=int(t),until=int(u),value=strength,source=source))
    for name,a,b,days,x,y in REGULAR[i]:
        for j in range(18):
            day=start+dt.timedelta(days=j)
            if str(day.weekday()) not in days:continue
            if i==8 and day.strftime('%m%d') in ('1225','1226','0101'):continue
            add(name,a,b,(day+dt.timedelta(minutes=x)).timestamp(),(day+dt.timedelta(minutes=y)).timestamp(),1,'Typical hours')
    def city():
        if i==5:
            base='https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/que-faire-a-paris-/records'
            for offset in (0,100,200):
                data=get(base,select='title,date_start,date_end,lat_lon',where=f"date_start >= date'{start.date()}' AND date_start < date'{end.date()}'",limit=100,offset=offset,order_by='date_start desc')
                for q in data['results']:
                    p=q['lat_lon']
                    if p and q['date_start'] and q['date_end']:
                        add(q['title'],p['lat'],p['lon'],stamp(q['date_start']),stamp(q['date_end']),.42,'Paris agenda')
                if len(data['results'])<100:break
        if i==6:
            schedule=get('https://statsapi.mlb.com/api/v1/schedule',sportId=1,teamId=137,startDate=start.date(),endDate=end.date())
            for day in schedule['dates']:
                for q in day['games']:
                    if q['venue']['id']!=2395 or q['status']['abstractGameState']=='Cancelled' or q['status']['detailedState'] in ('Cancelled','Postponed'):continue
                    t=stamp(q['gameDate'])
                    add('Giants · '+q['teams']['away']['team']['name'],37.7786,-122.3893,t,t+10800,3,'MLB · est. end')
        if i==7:
            sites={'BRYANT PARK':(40.7536,-73.9836),'UNION SQUARE':(40.7369,-73.9906),'MADISON SQUARE PARK':(40.742,-73.9876),'WASHINGTON SQUARE PARK':(40.7308,-73.9973),'TIMES SQUARE':(40.758,-73.9855),'TOMPKINS SQUARE PARK':(40.7265,-73.9816),'HERALD SQUARE':(40.7502,-73.9877)}
            for q in get('https://data.cityofnewyork.us/resource/tvpp-9vvx.json',event_borough='Manhattan',**{'$limit':1500}):
                for label,pt in sites.items():
                    if label in q.get('event_location','').upper():
                        a,b=[dt.datetime.fromisoformat(q[k]).replace(tzinfo=zone).timestamp() for k in ['start_date_time','end_date_time']]
                        add(q['event_name'],*pt,a,b,.65,'NYC permit');break
    def ticket():
        key=os.environ.get('TIDEHAVEN_TICKETMASTER')
        if not key:return
        _,lat,lon,*_=regions[i]
        data=get('https://app.ticketmaster.com/discovery/v2/events.json',apikey=key,latlong=f'{lat},{lon}',radius=10 if i==5 else 6,unit='km',size=150,sort='date,asc',endDateTime=end.astimezone(UTC).strftime('%Y-%m-%dT%H:%M:%SZ'))
        for q in data.get('_embedded',{}).get('events',[]):
            d=q['dates'];v=q['_embedded']['venues'][0];p=v.get('location')
            if not p or d['status']['code'] in ('cancelled','postponed') or 'dateTime' not in d['start']:continue
            t=stamp(d['start']['dateTime'])
            add(q['name'],float(p['latitude']),float(p['longitude']),t,t+9000,2,'Ticketmaster · est. end')
    for f in [city,ticket]:
        try:f()
        except Exception as exc:print(i,'events',type(exc).__name__,flush=True)
    return dict(source='Local calendar',rows=sorted(rows,key=lambda r:r['at']))
def gtfs_message(url):
    from google.transit import gtfs_realtime_pb2
    return gtfs_realtime_pb2.FeedMessage.FromString(request(url).content)
def gtfs(url):
    feed=gtfs_message(url)
    if feed.header.timestamp and abs(now()-feed.header.timestamp)>600:raise ValueError('stale')
    return feed.entity

def paris_service(custom,operations,bulletins,rows,alerts,adjust):
    # Fetch independently, then parse in stable order. Never expose a custom
    # URL (which can contain credentials) in status, logs or error messages.
    base='https://proxy.transport.data.gouv.fr/resource/sncf-gtfs-rt-'
    feeds=[('sncf-trip-updates',base+'trip-updates',[operations]),
           ('sncf-service-alerts',base+'service-alerts',[bulletins])]
    if custom:
        feeds.append(('custom',custom,[operations,bulletins]))
    sources=[]
    with ThreadPoolExecutor(3) as pool:
        jobs=[(name,pool.submit(gtfs_message,url),readers) for name,url,readers in feeds]
        for name,job,readers in jobs:
            status=dict(id=name,observed=0,error='')
            sources.append(status)
            before=len(rows),len(alerts),len(adjust)
            try:
                feed=job.result()
                t=feed.header.timestamp
                if not feed.IsInitialized() or t>2**63-1:
                    status['error']='invalid'
                elif not t:
                    status['error']='missing-timestamp'
                else:
                    status['observed']=t
                    age=now()-t
                    if abs(age)>600:
                        status['error']='stale' if age>0 else 'future'
                    else:
                        for read in readers:read(feed.entity)
            except Exception as exc:
                status['error']=type(exc).__name__
            if status['error']:
                del rows[before[0]:],alerts[before[1]:],adjust[before[2]:]
                print(5,'transit',name,status['error'],flush=True)
    failed=[s['id'] for s in sources if s['error']]
    if len(failed)==len(sources):return None  # Let the last good file expire.
    # Existing game readers display source and partial without parsing sources.
    source='SNCF'
    if all(s['error'] for s in sources[:2]):
        source='GTFS-RT · SNCF unavailable'
    else:
        if custom and 'custom' not in failed:source+=' + GTFS-RT'
        missing={'sncf-trip-updates':'trips','sncf-service-alerts':'alerts','custom':'custom'}
        if failed:source+=' · '+', '.join(missing[key] for key in failed)+' unavailable'
    return dict(source=source,rows=sorted(rows,key=lambda q:q['at'])[:180],
                alerts=alerts[:40],adjust=adjust,partial=bool(failed),failed=failed,sources=sources,
                observed=max(s['observed'] for s in sources if not s['error']))

def toei_stations():
    # Public station centroids locate the reported segment origin, never GPS.
    from pathlib import Path
    path=Path(__file__).with_name('toei_stations.json')
    return json.loads(path.read_text())

def service(i):
    start=now()
    rows=[];alerts=[];adjust=[];success=[]
    source={5:'SNCF',6:'BART',7:'Subway Now',8:'TfL',9:'Toei · ODPT',10:'FGC',11:'GTFS-RT'}[i]
    def note(text):
        text=' '.join(re.sub('<[^>]+>','',text).split())[:260]
        if text and text not in alerts:alerts.append(text)
    def eta(name,t,a=0,b=0):
        if start-30<=t<start+3600:rows.append(dict(text=name,at=t,lat=a,lon=b))
    def change(line,delay=0,cancel=False,day=0,train=0):
        if -60<=delay<=10800:adjust.append(dict(text=line,delay=delay,cancel=cancel,day=day,train=train))
    def bulletins(entities):
        for e in entities:
            if not e.HasField('alert'):continue
            a=e.alert
            if a.active_period and not any(p.start<=start and (not p.end or start<p.end) for p in a.active_period):continue
            text=a.description_text.translation or a.header_text.translation
            if not text:continue
            text=sorted(text,key=lambda v:0 if v.language=='en' else 1 if v.language=='fr' else 2)
            if i==5 and not re.search('Paris|Lyon Paris|Montparnasse|Bercy|Austerlitz|Saint.Lazare',text[0].text,re.I):continue
            note(text[0].text)
    def operations(entities):
        stops={'M16':('Embarcadero',37.7927,-122.397),'M20':('Montgomery',37.7892,-122.4016),'M30':('Powell',37.7846,-122.4073),'M40':('Civic Center',37.7794,-122.4138),'M50':('16th St',37.7652,-122.4198),'M60':('24th St',37.7524,-122.4185)}
        for e in entities:
            if e.HasField('vehicle'):
                v=e.vehicle;p=v.position
                if v.timestamp and abs(start-v.timestamp)<150 and near(i,p.latitude,p.longitude):
                    eta((v.trip.route_id or 'Vehicle')+' · reported position',start,p.latitude,p.longitude)
            if not e.HasField('trip_update'):continue
            u=e.trip_update;trip=u.trip
            if i==6:
                for s in u.stop_time_update:
                    code=s.stop_id.split('-')[0]
                    if code not in stops:continue
                    name,a,b=stops[code]
                    eta(name+' · '+s.stop_id,s.arrival.time or s.departure.time,a,b)
            if i==5:
                m=re.match(r'OCESN(\d+)[A-Z]',trip.trip_id)
                if not m or not trip.start_date.isdigit():continue
                train=int(m[1]);day=int(trip.start_date)
                stops_rt=[s for s in u.stop_time_update if s.stop_id[-8:] in ('87686006','87113001','87391003','87384008','87547000','87271007','87686667') or 'Paris' in s.stop_id]
                if trip.schedule_relationship==3:
                    change('',cancel=True,day=day,train=train)
                for s in stops_rt:
                    v=s.arrival if s.HasField('arrival') else s.departure
                    if v.HasField('delay'):change('',v.delay,False,day,train)
                    eta('SNCF '+str(train),v.time)
    def ny():
        data=get('https://api.subwaynow.app/routes')
        if abs(start-data['timestamp'])>240:raise ValueError('stale')
        for q in data['routes'].values():
            if q['status'] not in ('Good Service','No Service','Not Scheduled') and q['scheduled']:note(q['name']+' · '+q['status'])
    def times():
        data=get('https://api.subwaynow.app/stops/127')
        for direction,trips in data['upcoming_trips'].items():
            for q in trips:
                if abs(start-q['timestamp'])<=240:
                    eta(q['route_id']+' '+direction+' · Times Sq',q.get('estimated_current_stop_arrival_time') or q['current_stop_arrival_time'],40.75529,-73.987495)
    def tube():
        for line in get('https://api.tfl.gov.uk/Line/Mode/tube,dlr,overground,elizabeth-line,tram/Status'):
            for s in line['lineStatuses']:
                if s['statusSeverity']!=10:note(line['name']+' · '+s['statusSeverityDescription']+' '+s.get('reason',''))
                if s['statusSeverityDescription']=='Suspended':change(line['name'],cancel=True)
    def oxford():
        for q in get('https://api.tfl.gov.uk/StopPoint/940GZZLUOXC/Arrivals'):
            if abs(start-stamp(q['timestamp']))<240:eta(q['lineName']+' · Oxford Circus',stamp(q['expectedArrival']),51.5152,-.1419)
    def toei():
        from statistics import median
        points=toei_stations()
        per={}
        for v in get('https://api-public.odpt.org/api/v4/odpt:Train',**{'odpt:operator':'odpt.Operator:Toei'}):
            if stamp(v['dct:valid'])<start:continue
            k=v['odpt:railway'].split('.')[-1];delay=v.get('odpt:delay') or 0
            per.setdefault(k,[]).append(delay)
            a,b=points.get(v.get('odpt:fromStation'),(0,0))
            if near(i,a,b):
                eta(k+' · '+v['odpt:fromStation'].split('.')[-1]+(' → '+v['odpt:toStation'].split('.')[-1] if v.get('odpt:toStation') else ''),start,a,b)
        for name,seconds in per.items():
            if len(seconds)>=3:change(name,int(median(seconds)))
            if max(seconds)>=60:note(f'{name} · max delay {round(max(seconds)/60)} min')
    def toei_info():
        for v in get('https://api-public.odpt.org/api/v4/odpt:TrainInformation',**{'odpt:operator':'odpt.Operator:Toei'}):
            q=v.get('odpt:trainInformationText',{})
            if q.get('en'):note(q['en'])
            elif q.get('ja') and '遅延はありません' not in q['ja']:note(q['ja'])
    def fgc():
        for v in get('https://dadesobertes.fgc.cat/api/explore/v2.1/catalog/datasets/posicionament-dels-trens/records',limit=100)['results']:
            p=v.get('geo_point_2d')
            if not p or not near(i,p['lat'],p['lon']):continue
            if v.get('en_hora')=='False':note(v['lin']+' · off schedule')
            eta(v['lin']+' → '+v['desti']+' · reported',start,p['lat'],p['lon'])
    custom=os.environ.get(f'TIDEHAVEN_GTFS_RT_{i}')
    if custom and not custom.startswith('https://'):custom=None
    if i==5:return paris_service(custom,operations,bulletins,rows,alerts,adjust)
    bart='https://api.bart.gov/gtfsrt/'
    tasks={6:[lambda:operations(gtfs(bart+'tripupdate.aspx')),lambda:bulletins(gtfs(bart+'alerts.aspx'))],
           7:[ny,times],8:[tube,oxford],9:[toei,toei_info],10:[fgc],11:[]}[i]
    if custom:
        tasks.extend([lambda:operations(gtfs(custom)),lambda:bulletins(gtfs(custom))])
        source+=' + GTFS-RT'
    def attempt(f):
        try:f();success.append(True)
        except Exception as exc:print(i,'transit',type(exc).__name__,flush=True)
    if not tasks:return None
    with ThreadPoolExecutor(3) as pool:list(pool.map(attempt,tasks))
    if not success:return None
    return dict(source=source,rows=sorted(rows,key=lambda q:q['at'])[:180],alerts=alerts[:40],adjust=adjust,partial=len(success)<len(tasks))
