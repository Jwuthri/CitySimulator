"""Paris calendar adapters. Unix seconds throughout, no inferred police reports."""
import datetime as dt
import html
import os
import re
import unicodedata
from zoneinfo import ZoneInfo

import requests

PARIS = ZoneInfo("Europe/Paris")
PSG = "https://www.psg.fr/football-masculin/calendrier"
STADE = "https://www.stadefrance.com/fr/billetteries"
RADAR = "https://radarmanif.fr/api/v1/"
PRIM = "https://prim.iledefrance-mobilites.fr/marketplace/disruptions_bulk"
MONTHS = "janvier février mars avril mai juin juillet août septembre octobre novembre décembre".split()


def stamp(raw):
    value = dt.datetime.fromisoformat(raw)
    if not value.tzinfo:
        value = value.replace(tzinfo=PARIS)
    return int(value.timestamp())


def clean(text):
    return " ".join(html.unescape(re.sub("<[^>]+>", " ", text)).split())[:110]


def fold(text):
    return unicodedata.normalize("NFD", text.lower()).encode("ascii", "ignore").decode()


def row(kind, title, source, start, end, lat, lon, value, **extra):
    return dict(kind=kind, text=clean(title), source=source, at=start, until=end,
                lat=lat, lon=lon, value=value, **extra)


def psg(page):
    for card in re.split(r'<h2 class="sr-only">', page)[1:]:
        title = clean(card.partition("</h2>")[0]).split(" - ")[0]
        time = re.search(r'<time\s+datetime="([^"]+)"', card, re.I)
        if not time or not title.startswith("Paris Saint-Germain vs ") or "Parc des Princes" not in card:
            continue
        start = stamp(time[1])
        yield row("football", title.replace("Paris Saint-Germain", "PSG"), "PSG · est. end",
                  start, start+115*60, 48.8414, 2.253, 3, link=PSG)


def stade(page):
    for card in page.split('class="event-agenda-card__title">')[1:]:
        title = clean(card.partition("</h3>")[0])
        date = re.search(r'event-agenda-card__date">([^<]+)', card)
        if not date:
            continue
        words = date[1].lower().split()
        if len(words)<3 or words[-2] not in MONTHS or not words[-1].isdigit():
            continue
        # The venue index publishes dates only. Never present these as kickoff times.
        for day in re.findall(r'\b\d{1,2}\b', date[1]):
            start = int(dt.datetime(int(words[-1]), MONTHS.index(words[-2])+1,
                                    int(day), 20, tzinfo=PARIS).timestamp())
            yield row("stadium", title, "Stade de France · est. time", start, start+9000,
                      48.9245, 2.3601, 3, link=STADE)


def stadiums(i):
    today = dt.datetime.now(PARIS)
    rows, failed = [], []
    for url, parser in [(PSG, psg), (STADE, stade)]:
        try:
            response = requests.get(url, timeout=(5, 12))
            response.raise_for_status()
            found = list(parser(response.content.decode("utf8")))
            rows.extend(q for q in found if -8*86400 < q["at"]-today.timestamp() < 100*86400)
        except (ValueError, requests.RequestException) as exc:
            failed.append(parser.__name__)
            print("Paris", parser.__name__, type(exc).__name__, flush=True)
    if len(failed)==2:
        return None
    return dict(source="Stadium calendars", partial=bool(failed), rows=sorted(rows,key=lambda r:r["at"]))


def mobilisation(item):
    if (item.get("departement") or {}).get("code")!="75":
        return
    title = item["titre"]
    kind = "march"
    if item["type"]=="greve":
        kind = "strike" if re.search(r"\b(ratp|metro|rer|transports? en commun)\b",fold(title)) else "rally"
    elif item["type"]!="manifestation":
        kind = "rally"
    precise = item.get("precision")=="adresse" and item.get("lat") and item.get("lon")
    start = stamp(item["debut"])
    end = stamp(item["fin"]) if item.get("fin") else start+(86400 if item["journeeEntiere"] else 7200)
    source = item.get("source") or {}
    return row(kind,title,"RadarManif · "+clean(source.get("nom","Agenda"))+
               ("" if item.get("fin") else " · est. end"),start,end,
               item["lat"] if precise else 48.859, item["lon"] if precise else 2.326,
               1.3 if precise else .35, area=not precise,link=source.get("url") or item.get("page") or "")


def civic(i):
    today = dt.datetime.now(PARIS).date()
    response = requests.get(RADAR+"mobilisations",params=dict(departement="75",periode="toutes",
        depuis=str(today-dt.timedelta(days=2)),jusqua=str(today+dt.timedelta(days=30))),timeout=(5,12))
    response.raise_for_status()
    rows=[]
    for item in response.json()["data"]:
        try:
            event=mobilisation(item)
            if event and event["at"]<event["until"]:
                rows.append(event)
        except (KeyError,TypeError,ValueError):
            continue
    return dict(source="RadarManif",rows=sorted(rows,key=lambda r:r["at"]))


def prim_rows(doc):
    # Honour the disruption-to-object join. A notice about a single stop is
    # insufficient evidence to suspend its entire line.
    lines={}
    for line in doc["lines"]:
        mode=fold(line["mode"])
        code=line.get("shortName") or line["name"]
        if mode=="metro":
            lines[line["id"]]="M"+code
        elif mode in ("rer","rapidtransit","rail","train") and code in "ABCDE":
            lines[line["id"]]="RER "+code
    affected={}
    for obj in doc["impactedObjects"]:
        if obj["id"] in lines:
            for key in obj["disruptionIds"]:
                affected.setdefault(key,set()).add(lines[obj["id"]])
    for d in doc["disruptions"]:
        if d["id"] not in affected or d.get("cause")=="INFORMATION":
            continue
        title=d.get("title") or next((m["text"] for m in d.get("messages",[]) if m.get("text")),"Perturbation")
        text=fold(clean(title))
        kind="strike" if "greve" in text or "mouvement social" in text else "disruption"
        for period in d["applicationPeriods"]:
            start,end=stamp(period["begin"]),stamp(period["end"])
            if start>=end:
                continue
            for code in sorted(affected[d["id"]]):
                yield row(kind,code+" · "+title,"Île-de-France Mobilités",start,end,
                          48.859,2.326,.7,area=True,line=code)


def idfm(i):
    key=os.environ.get("TIDEHAVEN_PRIM")
    if not key:
        return None
    response=requests.get(PRIM,headers={"apikey":key},timeout=(5,15),allow_redirects=False)
    response.raise_for_status()
    return dict(source="IDFM",rows=sorted(prim_rows(response.json()),key=lambda r:r["at"])[:1500])
