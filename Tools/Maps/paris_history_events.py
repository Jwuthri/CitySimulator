"""Import a local ACLED event CSV for historical scenario playback in Paris."""
import argparse
import csv
import datetime as dt
import json
import os
from pathlib import Path
import tempfile
from zoneinfo import ZoneInfo

DEFAULT = Path.home()/"Library/Application Support/Harbor Works/Tidehaven/LiveParis/History/5/acled.json"


def history(records):
    for record in records:
        rec = {k.lower():v for k,v in record.items() if k}
        kind = {"Riots":"riot", "Protests":"march"}.get(rec.get("event_type"))
        if not kind or rec.get("country")!="France" or rec.get("time_precision")!="1":
            continue
        try:
            lat,lon = float(rec["latitude"]),float(rec["longitude"])
            if not (48.78<lat<48.96 and 2.2<lon<2.46):
                continue
            try:
                day=dt.date.fromisoformat(rec["event_date"])
            except ValueError:
                day=dt.datetime.strptime(rec["event_date"],"%d %B %Y").date()
        except (KeyError,TypeError,ValueError):
            continue
        # Event-level exports have no precise time of day. History rows never
        # activate automatically. Try now uses a two-hour scenario window.
        start=int(dt.datetime.combine(day,dt.time(14),ZoneInfo("Europe/Paris")).timestamp())
        yield dict(kind=kind,at=start,until=start+7200,lat=lat,lon=lon,area=rec.get("geo_precision")!="1",
                   text=rec["event_type"]+" · "+rec.get("location","Paris")[:55],value=2,
                   source="ACLED · history",link="https://acleddata.com",historical=True)


def main():
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("csv",type=Path)
    cli.add_argument("--output",type=Path,default=DEFAULT)
    args=cli.parse_args()
    with args.csv.open(encoding="utf-8-sig",newline="") as source:
        rows=sorted(history(csv.DictReader(source)),key=lambda r:r["at"])[-2000:]
    if not rows:
        cli.error("No dated Paris protest or riot records found. Existing history unchanged.")
    dst=args.output
    dst.parent.mkdir(exist_ok=True,parents=True)
    with tempfile.NamedTemporaryFile(mode="w",dir=dst.parent,delete=False) as tmp:
        json.dump(dict(rows=rows),tmp,allow_nan=False)
    os.replace(tmp.name,dst)
    print(f"Imported {len(rows)} Paris history scenarios into {dst}")


if __name__=="__main__":
    main()
