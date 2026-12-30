"""Aggregate public bird observations and municipal calendars. No sighting coordinates retained."""
from datetime import date,timedelta
from concurrent.futures import ThreadPoolExecutor
from regions import regions,out,cache
from pathlib import Path
import requests,json,math,struct,gzip,re
from functools import lru_cache
import holidays
from holidays.countries import france,united_states,united_kingdom,japan,spain,united_arab_emirates

def encode(kind,p=(0,0),q=(0,0),a=0,b=0,name='',values=()):
    name=name.encode('utf-8')[:128]
    return (struct.pack('<BffffiiH',kind,*p,*q,int(a),int(b),len(name))+name+
            struct.pack('<H',len(values))+struct.pack('<%dH'%len(values),*(min(65535,max(0,round(x))) for x in values)))

def packed(items):
    rows=list(items)
    if not rows:raise ValueError("No activity records")
    return gzip.compress(b'ACT1'+struct.pack('<i',len(rows))+b''.join(rows),3)

def calendar(i,year=None):
    y=year or date.today().year
    cls,region={5:(france.France,None),6:(united_states.UnitedStates,'CA'),7:(united_states.UnitedStates,'NY'),
            8:(united_kingdom.UnitedKingdom,'ENG'),9:(japan.Japan,None),10:(spain.Spain,'CT'),11:(united_arab_emirates.UnitedArabEmirates,None)}[i]
    dates=cls(years=range(y-1,y+3),subdiv=region,language='en_US')
    for d,label in sorted(dates.items()):
        yield encode(20,a=int(d.strftime('%Y%m%d')),name=label)
    # KHDA September-start private schools. Ranges include first and last day off.
    if i==11:
        for a,b in [(20251215,20260104),(20260706,20260830),(20261012,20261018),(20261214,20270103),(20270405,20270411),(20270703,20270829)]:
            yield encode(21,a=a,b=b,name='KHDA')
    if i in [6,7,8,10,9,5]:
        # Mid-year / summer closures shared by the large local systems, conservative ranges.
        for year in range(y-1,y+3):
            for a,b in {5:[(710,825)],6:[(615,810)],7:[(701,831)],8:[(725,828)],9:[(725,820),(326,403)],10:[(701,831)]}[i]:
                yield encode(22,a=year*10000+a,b=year*10000+b)

@lru_cache(None)
def identify(key):
    r=requests.get('https://api.gbif.org/v1/species/'+key,timeout=18)
    r.raise_for_status()
    s=r.json();name=s.get('canonicalName','')
    family=s.get('family','')
    k=1 if family in ('Anatidae','Rallidae','Podicipedidae') else 2 if family in ('Laridae','Phalacrocoracidae','Ardeidae') else 3 if family=='Corvidae' else 4 if family=='Columbidae' else 5
    return name,k

def observations(i,month):
    _,lat,lon,*_=regions[i]
    dx=.052/math.cos(math.radians(lat))
    params=dict(taxonKey=212,decimalLatitude=f'{lat-.052:.5f},{lat+.052:.5f}',decimalLongitude=f'{lon-dx:.5f},{lon+dx:.5f}',
        month=month,limit=0,facet='speciesKey',facetLimit=15,license=['CC0_1_0','CC_BY_4_0'],occurrenceStatus='PRESENT')
    r=requests.get('https://api.gbif.org/v1/occurrence/search',params=params,timeout=40)
    r.raise_for_status()
    return r.json()['facets'][0]['counts']
def almanac(i):
    rows=list(calendar(i))
    with ThreadPoolExecutor(3) as pool:
        for q,counts in enumerate(pool.map(lambda m:observations(i,m),[1,4,7,10])):
            found=0
            for record in counts:
                try:name,k=identify(record['name'])
                except requests.RequestException:continue
                if not name:continue
                rows.append(encode(23,a=q,b=k,name=name,values=[record['count']]))
                found+=1
                if found>=7 and any(r[0]==23 and r[21]==1 for r in rows):break
            if not found:raise ValueError('No seasonal bird sample')
    print('Seasonal records',i,len(rows),flush=True)
    return packed(rows)
if __name__=='__main__':
    import sys,traceback
    for i in list(map(int,sys.argv[1:])) or regions:
        try:(out/f'Almanac{i}.bin').write_bytes(almanac(i))
        except Exception:traceback.print_exc()
