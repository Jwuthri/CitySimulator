"""Compile Paris weather, dated works and empirical PSG corridor responses."""
from pathlib import Path
import re,collections,csv,datetime as dt,json,statistics as st
from zoneinfo import ZoneInfo
ROOT=Path(__file__).resolve().parents[2]
CACHE=ROOT/'Build/inputs/ParisSeason'
OUT=ROOT/'Assets/StreamingAssets/Regions'
PARIS=ZoneInfo('Europe/Paris')
TEST={'2026-05-02','2026-05-10','2026-12-12'}
def read(key):return json.loads((CACHE/key).read_bytes())
def shift(day,i):return str(dt.date.fromisoformat(day)+dt.timedelta(days=i))
def fixtures():
    games=read('games')
    if '2026-04-20' in games:games['2026-04-22']=[1140,games.pop('2026-04-20')[1]]
    return games

def weather():
    visibility=collections.defaultdict(list)
    with (CACHE/'met').open() as f:
        for r in csv.DictReader(f):
            if r['vsby'] in ('M',''):continue
            d=dt.datetime.fromisoformat(r['valid']).replace(tzinfo=dt.timezone.utc).astimezone(PARIS)
            visibility[d.strftime('%Y-%m-%dT%H:00')].append(float(r['vsby'])*1.60934)
    h=read('wx')['hourly'];days={}
    for i,k in enumerate(h['time']):
        data=days.setdefault(k[:10],[0.]*24)
        rain,temp,wind=[h[a][i] for a in ('precipitation','temperature_2m','wind_speed_10m')]
        if None in (rain,temp,wind):continue
        vis=st.mean(visibility.get(k,[10]))
        # Bounded mode-choice index. Coefficients are scenario assumptions.
        data[int(k[11:13])]=round(min(1,.45*min(1,rain/2)+.2*max(0,(wind-18)/25)+
            .2*max(0,(5-temp)/10,(temp-26)/10)+.15*max(0,(5-vis)/5)),4)
    return [dict(day=int(k.replace('-','')),stress=v) for k,v in days.items()]

def works():
    result=[]
    for r in read('works'):
        if not r['endtime'] or not r['polyline'] or r['type']!='CONSTRUCTION':continue
        path=list(map(float,r['polyline'].split()))
        xy=[]
        for lat,lon in zip(path[::2],path[1::2]):
            x,z=round(4088+(lon-2.326)*73240),round(4088+(lat-48.859)*111319.49)
            if 0<=x<=8176 and 0<=z<=8176:xy.extend([x,z])
        if xy:
            def stamp(k):return int(dt.datetime.fromisoformat(r[k]).timestamp())
            result.append(dict(start=stamp('starttime'),end=stamp('endtime'),xy=xy))
    return result

def observations(day,ids):
    data={}
    for key in ['day'+day,day]:
        if not (CACHE/key).exists():continue
        for r in read(key):
            arc=int(r['iu_ac'])
            if arc not in ids or r['etat_barre']!='Ouvert' or None in (r['q'],r['k']):continue
            t=dt.datetime.fromisoformat(r['t_1h'])-dt.timedelta(hours=1)
            if str(t.date())==day:data[arc,t.hour]=(r['q'],r['k'])
    return data

def fit(demand):
    games=fixtures()
    crowd={}
    for page in ('psg','next'):
        html=(CACHE/page).read_text().replace(chr(92)+'"','"')
        for n,opponent,date in re.findall(r'"attendance":(\d+),[^{}]{0,80}"description":"Paris vs ([^"]+)".{0,420}?"matchDate":"([^"]+)"',html):
            crowd[date]=(int(n),opponent)
    ids={s['id'] for s in demand['counters']}
    examples={};audit={}
    for day,(minute,name) in sorted(games.items()):
        peers=[shift(day,i) for i in (-14,-7,7,14) if shift(day,i) not in games]
        controls=[observations(k,ids) for k in peers]
        rows=[]
        for (arc,h),pair in observations(day,ids).items():
            offset=h-round(minute/60)
            if not -3<=offset<=2:continue
            ref=[d[arc,h] for d in controls if (arc,h) in d]
            if len(ref)<2:continue
            rows.append((arc,offset,[(st.median(x[i] for x in ref),pair[i]) for i in (0,1)]))
        audit[day]=dict(name=name,minute=minute,n=len(rows),test=day in TEST,attendance=crowd[day][0],opponent=crowd[day][1])
        examples[day]=rows
    pool=collections.defaultdict(list)
    for day,rows in examples.items():
        if day in TEST:continue
        for arc,j,pairs in rows:
            for i,(base,value) in enumerate(pairs):
                pool[arc,j,i].append((day,(value-base)*47500/crowd[day][0]))
    def estimate(arc,j,i,target=None):
        a=pool[arc,j,i]
        if len(a)<3:return 0
        values=[v for d,v in a]
        factor=1
        if target:
            factor=crowd[target][0]/47500
            # Partial pooling. Repeat closer observations once, keeping a
            # common prior even where an opponent visited only once.
            values.extend(v for d,v in a if d!=target and (crowd[d][1]==crowd[target][1] or
                (dt.date.fromisoformat(d).weekday()==dt.date.fromisoformat(target).weekday() and
                 abs(games[d][0]-games[target][0])<=90)))
        return round(st.median(values)*factor*len(a)/(len(a)+5),3)
    for day in TEST:
        rows=examples[day]
        for i,label in enumerate(('flow','occupancy')):
            def error(use):
                v=[abs(max(0,p[i][0]+use*estimate(a,j,i,day))-p[i][1]) for a,j,p in rows]
                return round(sum(v)/(len(v) if i else sum(p[i][1] for a,j,p in rows)/100),3)
            audit[day][label]=[error(0),error(1)]
    trained=sum(bool(v) for d,v in examples.items() if d not in TEST)
    assert trained>=20,trained
    print('train',trained,'holdout',[(k,audit[k]) for k in sorted(TEST)])
    (CACHE/'audit.json').write_text(json.dumps(audit,indent=2))
    return [dict(id=a,day=int(d.replace('-','')) if d else 0,q=[round(estimate(a,j,0,d)) for j in range(-3,3)],k=[estimate(a,j,1,d) for j in range(-3,3)]) for a in sorted(ids) for d in [None,*sorted(games)]]

def bus(demand):
    # Forecast regular demand from other Saturdays with reliable reporting.
    counts=collections.defaultdict(collections.Counter)
    for r in read('../ParisMobility/sd.raw'):
        d=r['jour'][:10]
        if d in TEST or d in fixtures_cache:continue
        if dt.date.fromisoformat(d).weekday()==5:counts[r['id_groupoflines']][d]+=r['n'] or 0
    codes=read('codes')
    audit=[]
    for l in demand['lines']:
        if l['tram']:continue
        g=l['group'];a=counts[g]
        base=sum(l['base'][72:96])
        if base<1:continue
        # Require a persistent identifier before adopting a lower seasonal level.
        later=[v for k,v in a.items() if k>='2026-05-01']
        stable=len(later)>=5 and st.median(later)>.45*base
        ref=st.median(later) if stable else st.median([v for k,v in a.items() if k<'2026-05-01'] or [base])
        ratio=max(.7,min(1.2,ref/base))
        audit.append(dict(group=g,name=l['name'],stable=stable,scale=round(.5+.5*ratio,4),
            codes=[r for r in codes if r['id_groupoflines']==g]))
    (CACHE/'bus-audit.json').write_text(json.dumps(audit,indent=2))
    return [{k:r[k] for k in ('group','scale')} for r in audit]

if __name__=='__main__':
    demand=json.loads((OUT/'ParisMobility.json').read_bytes())
    fixtures_cache=fixtures()
    data=dict(sites=fit(demand),days=weather(),works=works(),buses=bus(demand))
    print({k:len(v) for k,v in data.items()})
    (OUT/'ParisSeason.json').write_text(json.dumps(data,separators=(',',':')))
