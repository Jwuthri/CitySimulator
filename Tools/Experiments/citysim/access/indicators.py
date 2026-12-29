"""Refresh economic data separately from the blind forecast. Never overwrite bundled inputs."""

import argparse
import datetime as dt
import json
from hashlib import sha256
from pathlib import Path
from urllib.request import Request, urlopen
from xml.etree import ElementTree as ET
from zoneinfo import ZoneInfo

EU = "https://ec.europa.eu/eurostat/api/dissemination/statistics/1.0/data/"
CATEGORIES = {
    "prices": "TOTAL",
    "rent": "CP041",
    "food": "CP01",
    "energy": "CP045",
    "diesel": "CP07221",
    "petrol": "CP07222",
    "rail": "CP0731",
}
SOURCES = {
    key: EU + "prc_hicp_minr?geo=FR&unit=I25&coicop18=" + code
    for key, code in CATEGORIES.items()
}
SOURCES.update(
    unemployment=EU + "une_rt_m?geo=FR&sex=T&age=TOTAL&unit=PC_ACT&s_adj=SA",
    wage="https://api.insee.fr/series/BDM/V1/data/SERIES_BDM/000879877",
    cac="https://query1.finance.yahoo.com/v8/finance/chart/%5EFCHI?range=20y&interval=1mo",
)


def series(key, raw):
    if key == "wage":
        return {
            o.attrib["TIME_PERIOD"]: float(o.attrib["OBS_VALUE"])
            for o in ET.fromstring(raw).iter()
            if o.tag.split("}")[-1] == "Obs" and "OBS_VALUE" in o.attrib
        }
    body = json.loads(raw)
    if key == "cac":
        data = body["chart"]["result"][0]
        if data["meta"]["symbol"] != "^FCHI":
            raise ValueError("Wrong market index")
        return {
            dt.datetime.fromtimestamp(t, ZoneInfo("Europe/Paris")).strftime(
                "%Y-%m"
            ): round(v, 2)
            for t, v in zip(data["timestamp"], data["indicators"]["quote"][0]["close"])
            if v is not None
        }
    if body["id"][-1] != "time" or any(i != 1 for i in body["size"][:-1]):
        raise ValueError("Expected one monthly French series")
    return {
        m: body["value"][str(i)]
        for m, i in body["dimension"]["time"]["category"]["index"].items()
        if str(i) in body["value"]
    }


def read(url):
    with urlopen(Request(url, headers={"User-Agent": "Mozilla/5.0"}), timeout=60) as f:
        return f.read()


def snapshot(month, pass_eur, fare_source, reader=read):
    """Only retain observations through the requested month, plus the year-earlier comparison."""
    end = dt.date.fromisoformat(month + "-01")
    if end.replace(day=28) + dt.timedelta(days=4) > dt.date.today():
        raise ValueError("Use a completed month")
    last = f"{end.year - 1}-{end.month:02d}"
    now = {"pass": pass_eur}
    prior = {}
    sources = {"pass": {"url": fare_source}}
    for k, url in SOURCES.items():
        raw = reader(url)
        levels = series(k, raw)
        now[k], prior[k] = levels[month], levels[last]
        sources[k] = {"url": url, "sha256": sha256(raw).hexdigest()}
    return {"month": month, "values": now, "previous": prior, "sources": sources}


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("month")
    p.add_argument("pass_eur", type=float)
    p.add_argument("source")
    p.add_argument("out", type=Path)
    args = p.parse_args()
    result = snapshot(args.month, args.pass_eur, args.source)
    with args.out.open("x") as f:
        json.dump(result, f, indent=2, allow_nan=False)
