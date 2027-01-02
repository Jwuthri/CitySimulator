"""Read dated operator departures. Leave ambiguous days to the existing seasonal model."""
import datetime as dt
import io
import re
import unicodedata
from zoneinfo import ZoneInfo
from urllib.parse import urljoin, urlparse

from bs4 import BeautifulSoup
import requests

SHUTTLE = 'https://www.batobus.com/fr/informations-pratiques'
MOUCHES = 'https://www.bateaux-mouches.fr/fr/croisiere/informations'
PARISIENS = 'https://www.bateauxparisiens.com/fr/croisieres-promenade.html'
PDF = 'https://www.bateauxparisiens.com/upload/pdf/1320/4_New%20FR%20Horaires%202026-2027.fr.pdf'
WEEK = 'lundi mardi mercredi jeudi vendredi samedi dimanche'.split()
MONTHS = 'janvier fevrier mars avril mai juin juillet aout septembre octobre novembre decembre'.split()
MONTH = '('+'|'.join(MONTHS)+')'
DATES = re.compile(r'du (\d{1,2})(?:er)?(?: '+MONTH+r')?(?: (20\d\d))? au (\d{1,2})(?:er)? '+MONTH+r' (20\d\d)')
TIME = re.compile(r'\b(\d{1,2})\s*[h:]\s*(\d\d)\b')


def plain(text):
    s = unicodedata.normalize('NFD', text.lower())
    return ' '.join(''.join(c for c in s if not unicodedata.combining(c)).split())


def dates(match):
    d, m, y, end, month, year = match.groups()
    a, b = MONTHS.index(m or month)+1, MONTHS.index(month)+1
    return dt.date(int(y or int(year)-(a>b)), a, int(d)), dt.date(int(year), b, int(end))


def clocks(s):
    return [60*int(h)+int(m) for h,m in TIME.findall(s) if int(m)<60 and 7<=int(h)<=23]


def days(today):
    for n in range(21):
        yield today+dt.timedelta(days=n)


def shuttle(page, today):
    text = plain(page.get_text(' ',strip=True))
    period = DATES.search(text)
    if not period:
        return {}
    first, last = dates(period)
    slots = {}
    for a,b,h1,m1,h2,m2 in re.findall(r'du (\w+) au (\w+) (\d\d):([0-5]\d) a (\d\d):([0-5]\d)',text[period.end():period.end()+300]):
        if a in WEEK and b in WEEK:
            for day in range(WEEK.index(a), WEEK.index(b)+1):
                slots[day] = (60*int(h1)+int(m1),60*int(h2)+int(m2))
    if not slots and 'tous les jours' in text[period.end():period.end()+100]:
        times = clocks(text[period.end():period.end()+100])
        if len(times)==2:
            slots = dict.fromkeys(range(7),times)
    result = {}
    for day in days(today):
        if first<=day<=last and day.weekday() in slots:
            start, stop = slots[day.weekday()]
            if 480<=start<stop<=1320:
                count=max(1,round((stop-start)/25.5))
                result[day]=[start+round(i*(stop-start)/count) for i in range(count+1)]
    return result


def school_breaks(today):
    portal="https://data.education.gouv.fr/api/explore/v2.1/catalog/datasets/fr-en-calendrier-scolaire/records"
    where=f"location='Paris' and end_date>=date'{today}' and start_date<date'{today+dt.timedelta(days=22)}'"
    response=requests.get(portal,params={"where":where,"limit":100},timeout=20)
    response.raise_for_status()
    def local(value):
        return dt.datetime.fromisoformat(value).astimezone(ZoneInfo("Europe/Paris")).date()
    holidays=set()
    for row in response.json()["results"]:
        if 'vacances' in plain(row['description']):
            start,stop=local(row['start_date']),local(row['end_date'])
            holidays.update(d for d in days(today) if start<=d<stop)
    return holidays


def mouches(page, today):
    text = plain(page.get_text(' ',strip=True))
    m = re.search(r'toutes les (\d+) minutes entre (\d{1,2}h\d\d) et (\d{1,2}h\d\d)',text)
    if not m:
        return {}
    start,stop = clocks(m.group())
    interval=int(m[1])
    if not (10<=interval<=90 and 480<=start<stop<=1380):
        return {}
    result={day:list(range(start,stop+1,interval)) for day in days(today)}
    extra=re.search(r'toutes les (\d+) minutes a partir de (\d{1,2})h et bateau supplementaire a (\d{1,2})h en periode de vacances scolaires',text)
    if extra:
        spacing,switch,late=map(int,extra.groups())
        if 10<=spacing<=60 and start<switch*60<=stop<late*60<1440:
            try:
                for day in school_breaks(today):
                    result[day]=list(range(start,switch*60,interval))+list(range(switch*60,stop+1,spacing))+[late*60]
            except (requests.RequestException,ValueError,KeyError) as exc:
                print("School holidays unavailable",exc)
    return result


def pdf_days(text,today):
    result={}
    text=re.sub(r'(?<=\d)infos pratiques',' infos pratiques',plain(text))
    periods=list(DATES.finditer(text))
    for i,period in enumerate(periods):
        first,last=dates(period)
        body=text[period.end():periods[i+1].start() if i+1<len(periods) else None]
        for item in re.split(r'departs? ',body)[1:]:
            if ':' not in item:
                continue
            label, times = item.split(':',1)
            values=clocks(times)
            if not 4<=len(values)<=60 or sorted(set(values))!=values:
                continue
            weekdays={i for i,w in enumerate(WEEK) if w in label}
            if 'tous les jours' in label:
                weekdays=set(range(7))
            elif ' au ' in label and len(weekdays)==2:
                weekdays=set(range(min(weekdays),max(weekdays)+1))
            for day in days(today):
                if first<=day<=last and day.weekday() in weekdays and day.strftime('%d/%m') not in label:
                    result[day]=values
    return result


def fetch(url):
    r=requests.get(url,timeout=20)
    r.raise_for_status()
    return BeautifulSoup(r.content,'html.parser')


def parisiens(today):
    from pypdf import PdfReader
    urls=[]
    try:
        for a in fetch(PARISIENS).select('a[href]'):
            url=urljoin(PARISIENS,a['href'])
            if (urlparse(url).hostname=='www.bateauxparisiens.com' and url.startswith('https://')
                and 'horaire' in url.lower() and url.lower().endswith('.pdf')):
                urls.append(url)
    except requests.RequestException as exc:
        print('Bateaux Parisiens season page unavailable',exc)
    for url in dict.fromkeys(urls[:3]+[PDF]):
        try:
            r=requests.get(url,timeout=25)
            r.raise_for_status()
            doc=PdfReader(io.BytesIO(r.content))
            rows=pdf_days(' '.join(page.extract_text() for page in doc.pages[:15]),today)
            if rows:
                return rows
        except Exception as exc:
            print('Cruise PDF unavailable',exc)
    return {}


def refresh(today, previous):
    by_day={(row['line'],row['date']):row for row in previous if row['date']>=today.isoformat()}
    missing=[]
    for line,job in enumerate([lambda:shuttle(fetch(SHUTTLE),today),lambda:mouches(fetch(MOUCHES),today),
                               lambda:parisiens(today)]):
        try:
            rows=job()
            if today not in rows:
                missing.append(line)
            for day,times in rows.items():
                by_day[line,day.isoformat()]=dict(line=line,date=day.isoformat(),times=times)
            print('Boat calendar',line,len(rows),'days')
        except Exception as exc:
            print('Calendar unavailable',line,exc)
            missing.append(line)
    if len(missing)==3:
        raise ValueError('No usable boat calendar')
    return dict(days=list(by_day.values()),missing=missing)


def summary(data,today):
    missing=data['missing']
    text=f'{3-len(missing)}/3 operators'
    for line in missing:
        if any(day['line']==line and day['date']==today.isoformat() for day in data['days']):
            status='cached'
        elif line==2 and dt.date(2026,11,2)<=today<=dt.date(2027,3,25):
            status='winter table'
        else:
            status='estimate'
        text+=' · '+('Batobus','Mouches','Parisiens')[line]+' '+status
    return text
