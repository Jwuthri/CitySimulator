"""Local Live Paris maintenance process. Only data files cross the player boundary."""
import argparse
import contextlib
import datetime as dt
import fcntl
import gzip
import json
import os
import shutil
import struct
import sys
import tempfile
import time
import traceback
import zipfile
import subprocess
import zlib
from pathlib import Path
from zoneinfo import ZoneInfo

import certifi

ZONE = ZoneInfo("Europe/Paris")
# Use the same intervals as ParisUpdates.cs. A first run uses existing editions
# for large static surveys. The first holiday calendar is fetched on entry.
JOBS = dict(boats=7, trains=1, transit=1, counts=7, layers=7, footfall=30, bikes=7, map=30)
SEED = dict(transit="2026-12-29", trains="2026-12-29", counts="2026-12-13",
            layers="2026-12-29", footfall="2026-12-30", bikes="2026-12-29", map="2026-12-20")
FILES = dict(boats=["ParisBoats.json"], trains=["ParisMainline.bin"], transit=["ParisTransit.bin"],
             counts=["ParisCounts.bin"], layers=["ParisLayers.json"], footfall=["ParisFootfall.json"],
             bikes=["ParisVelib.bin","ParisVelibSample.bin"],
             map=["5.city","ParisWorld.bin","ParisLife.bin","ParisLinks.bin","ParisSeine.json",
                  "Paris7.png","Paris9.png","Paris11.png","5.roads","5.fit"])


def checksum(file):
    value=0
    with file.open("rb") as stream:
        while data:=stream.read(1024*1024):
            value=zlib.crc32(data,value)
    return value


def write_json(path, data):
    tmp=path.with_suffix(".tmp")
    tmp.write_text(json.dumps(data,ensure_ascii=False,separators=(',',':')),encoding="utf-8")
    tmp.replace(path)


def previous(state, seed, key):
    return state.parent/key["folder"] if key.get("folder") else seed


def street_fit_due(folder):
    try:
        with gzip.open(folder/"5.fit","rb") as src:
            return src.read(4)!=b"FIT2"
    except (OSError, EOFError, zlib.error):
        return True


def valid(folder, job, row):
    try:
        files=FILES[job]
        # Validate legacy sets against their original checksums. A present
        # companion without its checksum is never accepted.
        while job=="map" and len(files)>8 and len(row["sizes"])<len(files) and not (folder/files[-1]).exists():
            files=files[:-1]
        return len(row["checks"])==len(row["sizes"])==len(files) and all((folder/name).stat().st_size==row["sizes"][i] and
                   checksum(folder/name)==row["checks"][i] for i,name in enumerate(files))
    except (KeyError,IndexError,OSError,TypeError):
        return False


def service(job, work, out, today):
    missed = {}
    if job=="transit":
        import live_transit as feed
        import check_live_transit as check
        feed.CACHE=work
        file=feed.download()
        check.OUT=out/"ParisTransit.bin"
        with zipfile.ZipFile(file) as gtfs:
            feed.compile_feed(gtfs,check.OUT)
        check.verify(file)
    else:
        import live_trains as feed
        import check_live_trains as check
        feed.CACHE=check.CACHE=work
        for name,url in feed.SOURCES.items():
            dest=work/name
            try:
                subprocess.run(["/usr/bin/curl","-fsSL","--user-agent","Tidehaven local map viewer/1.0","--max-time","150","--retry","1","-o",str(dest),url],check=True)
            except subprocess.CalledProcessError:
                if name!="tracks.geojson":
                    raise
                # Track geometry rotates less often than the published timetable.
                print("Keeping the previous railway alignments")
                shutil.copyfile(Path(__file__).with_name(name),dest)
        check.OUT=out/"ParisMainline.bin"
        with zipfile.ZipFile(work/"sncf.zip") as sncf, zipfile.ZipFile(work/"eurostar.zip") as euro:
            missed = feed.compile_feed(sncf,euro,check.OUT)
        check.verify(missed)
    with gzip.open(check.OUT) as f:
        magic, day, a, b=struct.unpack("<4siBB",f.read(10))
    epoch=dt.datetime.strptime(str(day),"%Y%m%d").date()
    if not epoch+dt.timedelta(days=a)<=today<=epoch+dt.timedelta(days=b):
        raise ValueError("No scheduled coverage today")
    return str(epoch+dt.timedelta(days=b)) + (f" · {len(missed)} omitted" if missed else "")


def counts(work,out,today):
    import live_paris as feed
    feed.CACHE,feed.OUT=work,out/"ParisCounts.bin"
    # Leave a full week for delayed publication. Avoid 167/169-hour weeks.
    start=today-dt.timedelta(days=today.weekday()+14)
    def offset(d):
        return dt.datetime.combine(d,dt.time(),ZONE).utcoffset()
    if offset(start)!=offset(start+dt.timedelta(days=7)):
        start-=dt.timedelta(days=7)
    feed.build(start)
    return str(start)


def layers(work,out,old,seed):
    import live_layers as feed
    feed.CACHE=work
    feed.OUT=out/"ParisLayers.json"
    cached={(r["host"],r["id"]):r for r in json.loads((old/feed.OUT.name).read_bytes())["layers"]}
    # An existing cache may predate newly verified spatial queries in the app.
    if old!=seed:
        for item in json.loads((seed/feed.OUT.name).read_bytes())["layers"]:
            key=(item["host"],item["id"])
            if item.get("rechecked") and "point" in item and "point" not in cached.get(key,{}):
                cached[key]=item
    feed.download()
    rows=feed.compile_index()
    if len(rows)<len(cached)*.75:
        raise ValueError("Incomplete catalogue")
    for host in feed.HOSTS:
        candidates=[r for r in rows if r["host"]==host and "point" in r]
        known={}
        for row in candidates:
            prior=cached.get((host,row["id"]),{})
            if row["point"]==prior.get("point") and row["keys"]==prior.get("keys"):
                known[row["id"]]=int(prior["nearby"])
        # Do not redo thousands of identical location probes per installation.
        write_json(work/(host+".checks"),known)
        feed.probe((host,candidates,True))
        # A rate-limited discovery query should not invalidate all the verified
        # layers. Keep unprobed entries as links until the next weekly check.
        path=work/(host+".checks")
        results=json.loads(path.read_text())
        for row in candidates:
            results.setdefault(row["id"],"Unavailable")
        write_json(path,results)
    feed.publish(rows)
    if sum('point' in r for r in rows)<sum('point' in r for r in cached.values())*.75:
        raise ValueError("Too few working layers")
    return str(len(rows))


def bikes(work,out,today):
    from concurrent.futures import ThreadPoolExecutor
    import live_velib as feed
    import check_live_velib as check
    feed.CACHE=check.CACHE=work
    feed.OUT=out/"ParisVelib.bin"
    check.OUT=out
    end=today-dt.timedelta(days=today.weekday()+7)
    feed.WINDOW=f"date >= date'{end-dt.timedelta(days=28)}' and date < date'{end}'"

    def record():
        snapshots=work/"samples"
        snapshots.mkdir()
        for i in range(6):
            if i:
                time.sleep(62)
            feed.download(f"samples/{i}.json",feed.BASE+"station_status.json")
    with ThreadPoolExecutor(1) as pool:
        task=pool.submit(record)
        feed.inputs()
        feed.network()
        feed.compile_routes()
        task.result()
    feed.sample()
    check.check()
    return str(end)


def compile_job(job, work, out, old, seed, today):
    if job in ("trains","transit"):
        return service(job,work,out,today)
    if job=="counts":
        return counts(work,out,today)
    if job=="boats":
        from update_boats import refresh, summary
        file=old/"ParisBoats.json"
        data=refresh(today,json.loads(file.read_bytes())["days"] if file.exists() else [])
        write_json(out/file.name,data)
        return summary(data,today)
    if job=="layers":
        return layers(work,out,old,seed)
    if job=="footfall":
        from live_footfall import compile_profiles
        return compile_profiles(work,out,today)
    if job=="bikes":
        return bikes(work,out,today)
    from update_map import survey
    return survey(work,out,seed)


def run(root,seed,force=(),refresh_transit=False):
    path=root/"state.json"
    try:
        entries={r["id"]:r for r in json.loads(path.read_text())["entries"] if r["id"] in JOBS}
    except (OSError,ValueError,KeyError,TypeError):
        entries={}
    today=dt.datetime.now(ZONE).date()

    def publish(active=""):
        write_json(path,dict(entries=list(entries.values()),active=active))

    for job,period in JOBS.items():
        row=entries.setdefault(job,dict(id=job,stamp=SEED.get(job,""),folder="",retry=0))
        if row.get("folder") and not valid(previous(path,seed,row),job,row):
            row.update(folder="",stamp="",retry=0)
        if force and job not in force:
            continue
        stamp=dt.date.fromisoformat(row["stamp"]) if row.get("stamp") else dt.date.min
        # A current tunnel-aware survey can be upgraded completely offline.
        # Preserve its actual map date when publishing the new geometry.
        backfill=(not force and job=="map" and row.get("folder") and
                  len(row["sizes"])>=len(FILES[job])-1 and 0<=(today-stamp).days<period and
                  street_fit_due(previous(path,seed,row)))
        if backfill or (job=="map" and row.get("folder") and len(row["sizes"])<len(FILES[job])):
            stamp=dt.date.min
        if not force and not (refresh_transit and job in ("trains","transit")) and (0<row.get("retry",0)-time.time()<3601 or 0<=(today-stamp).days<period):
            continue
        publish(job)
        print("Refreshing",job,today,flush=True)
        # Incomplete conversions are never visible. Only a complete directory
        # may become current, via an atomic replacement of the index.
        try:
            with tempfile.TemporaryDirectory(prefix=".stage-",dir=root) as temp:
                work=Path(temp)
                out=work/"data"
                out.mkdir()
                old=previous(path,seed,row)
                if backfill:
                    from fit_blocks import prepare
                    for name in FILES[job][:-1]:
                        shutil.copyfile(old/name,out/name)
                    prepare(out,5)
                    note=row.get("note","")
                else:
                    note=compile_job(job,work,out,old,seed,today)
                sizes=[(out/name).stat().st_size for name in FILES[job]]
                if min(sizes)<=0:
                    raise ValueError("Empty output")
                checks=[checksum(out/name) for name in FILES[job]]
                if not row.get("folder") or row.get("checks")!=checks:
                    folder=job+"-"+str(time.time_ns())
                    out.rename(root/folder)
                    row.update(folder=folder,checks=checks,sizes=sizes)
                row.update(stamp=row["stamp"] if backfill else str(today),retry=0,issue="",note=note)
                print("Ready",job,note,flush=True)
        except Exception as exc:
            traceback.print_exc()
            row.update(issue=type(exc).__name__,retry=int(time.time())+3600)
        publish()
    publish()
    # Keep recently used files available to an already running spectator.
    current={r["folder"] for r in entries.values()}
    for child in root.iterdir():
        prefix,_,number=child.name.partition("-")
        expired=prefix in JOBS and number.isdecimal() and time.time()-child.stat().st_mtime>7*86400
        if child.name not in current and child.is_dir() and (expired or child.name.startswith(".stage-")):
            shutil.rmtree(child,ignore_errors=True)


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("cache",type=Path)
    parser.add_argument("seed",type=Path)
    parser.add_argument("--force",nargs="+",choices=JOBS)
    parser.add_argument("--district",type=int,choices=range(5,12))
    parser.add_argument("--pulse",type=int,choices=range(5,12))
    parser.add_argument("--world",type=int,choices=range(6,12))
    parser.add_argument("--refresh-transit",action="store_true")
    args=parser.parse_args()
    root,seed=args.cache.resolve(),args.seed.resolve()
    if not (seed/"5.city").is_file() or root==seed:
        raise ValueError("Missing bundled map")
    root.mkdir(parents=True,exist_ok=True)
    os.environ["SSL_CERT_FILE"]=certifi.where()
    os.environ["PATH"]="/usr/bin:/bin:/usr/sbin:/sbin"
    os.nice(10)
    with (root/"lock").open("a") as lock:
        try:
            fcntl.flock(lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
        except BlockingIOError:
            return
        with (root/"update.log").open("w",buffering=1) as log, contextlib.redirect_stdout(log), contextlib.redirect_stderr(log):
            if args.district:
                import city_survey
                city_survey.update(args.district,root,seed)
            elif args.pulse:
                import live_pulse
                live_pulse.run(args.pulse,root)
            elif args.world:
                from live_world import update
                update(args.world,root,seed,args.refresh_transit)
            else:
                run(root,seed,args.force,args.refresh_transit)


if __name__=="__main__":
    main()
