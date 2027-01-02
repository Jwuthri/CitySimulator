"""Compile the Paris end of SNCF and Eurostar services for Live Paris."""
import collections
import datetime as dt
import functools
import json
import struct
import gzip
import sys
import urllib.request
import zipfile

import numpy as np
from shapely.geometry import LineString
from shapely.ops import substring

from live_transit import ROOT, rows, groups, seconds, world, encode

CACHE = ROOT / "Build/inputs/ParisRail"
OUT = ROOT / "Assets/StreamingAssets/Regions/ParisMainline.bin"
SOURCES = {
    "sncf.zip": "https://eu.ftp.opendatasoft.com/sncf/plandata/Export_OpenData_SNCF_GTFS_NewTripId.zip",
    "eurostar.zip": "https://integration-storage.dm.eurostar.com/gtfs-prod/gtfs_static_commercial_v2.zip",
    "tracks.geojson": "https://api.trainnomade.fr/donnees/v1/traces-ferroviaires.geojson",
}
LIMIT = 65000
HALLS = {
    "87113001": "Gare de l’Est", "87271007": "Gare du Nord", "87384008": "Saint-Lazare",
    "87391003": "Montparnasse", "87391102": "Montparnasse Vaugirard",
    "87547000": "Austerlitz", "87686006": "Gare de Lyon", "87686667": "Bercy",
    "paris_nord": "Gare du Nord",
}
BRANDS = {
    "TGV INOUI": (5, "TGV", 0xB42563), "Lyria": (5, "Lyria", 0xED3236),
    "OUIGO": (5, "OUIGO", 0x04AFCC), "Train TER": (6, "TER", 0x3179DC),
    "INTERCITES": (7, "IC", 0x984FC1), "INTERCITES de nuit": (7, "Nuit", 0x364081),
    "Eurostar": (8, "Eurostar", 0xFFD34A),
}

def download():
    CACHE.mkdir(parents=True, exist_ok=True)
    for name, url in SOURCES.items():
        print("Downloading", name, flush=True)
        part = CACHE / (name + ".part")
        request = urllib.request.Request(url, headers={"User-Agent": "Tidehaven local map viewer/1.0"})
        with urllib.request.urlopen(request, timeout=120) as r:
            part.write_bytes(r.read())
        if name.endswith(".zip"):
            with zipfile.ZipFile(part) as z:
                if z.testzip():
                    raise ValueError("Damaged timetable " + name)
        elif not json.loads(part.read_bytes())["features"]:
            raise ValueError("Missing track geometry")
        part.replace(CACHE / name)


def calendar(z):
    # Both operators publish explicit dates. Do not treat an absent weekday
    # calendar as daily service.
    if "calendar.txt" in z.namelist():
        raise ValueError("Check new weekly calendar before importing")
    days = collections.defaultdict(set)
    for r in rows(z, "calendar_dates"):
        if r["exception_type"] == "1":
            days[r["service_id"]].add(r["date"])
    return days


def pack(fmt, *values):
    return struct.pack("<" + fmt, *values)


def append_track(a, b):
    # The mapped platform centres may differ on either side of a call.
    gap = np.linalg.norm(a[-1]-b[0])
    if gap > 320:
        raise ValueError(f"Station alignment gap {gap:.1f} m")
    return np.vstack((a, b[1:] if gap < 1 else b))


def join_corridor(tracks, stops):
    """Join surveyed legs of a known through route without adding GTFS calls."""
    start, end = stops[0], stops[-1]
    if (start,end) in tracks:
        return
    legs = [tracks.get(pair) for pair in zip(stops,stops[1:])]
    if any(leg is None for leg in legs):
        return
    try:
        line = functools.reduce(append_track,legs)
    except ValueError:
        # Keep this pair unresolved. Only trips actually using it are affected.
        return
    tracks[start,end], tracks[end,start] = line, line[::-1]


def corridors(euro):
    tracks = {}
    for f in json.loads((CACHE/"tracks.geojson").read_bytes())["features"]:
        a, b = f["properties"]["troncon_id"].split("-")
        pts = world(f["geometry"]["coordinates"])
        tracks[a, b], tracks[b, a] = pts, pts[::-1]

    # Mantes-la-Jolie → Bréval → Bueil → Évreux Normandie. TER express
    # services may skip both intermediate stations on this same rail line.
    join_corridor(tracks, ("87381509", "87381624", "87387092", "87387001"))

    # Some seasonal express pairs aren't in the monthly OSM-derived snapshot.
    # Reuse a train on the same approach, only as far as the local map limit.
    # No direct chord to the distant station is ever drawn.
    for start, via, ends in [
        ("87113001", "87116582", ["87174003"]),  # TER via Château-Thierry
        ("87384008", "87444000", ["87444265"]),  # Saint-Lazare via Mantes
        ("87391003", "87471003", ["87476606", "87473009", "87471300", "87485490"]),
        ("87393702", "87571240", ["87571216"]),  # LGV Atlantique
        ("87547000", "87751081", ["87775007", "87763300", "87761783","87761007"]),
        ("87686006", "87723197", ["87745000", "87182063", "87747006",
                                  "87741645","87741306","87745497","87761007","87746370"]),
        ("87686667", "87696005", ["87696260"]),
        ("87686667", "87683102", ["87682302"]),
    ]:
        for end in ends:
            tracks.setdefault((start, end), tracks[start, via])
    for a, b, c in [("87545137","87543090","87543074"), ("87384008","87381509","87415885")]:
        tracks.setdefault((a,c), append_track(tracks[a,b], tracks[b,c]))
    tracks.setdefault(("87545137","87543066"), tracks["87545137","87543074"])
    # Bercy trains join the Gare de Lyon line before Villeneuve-Saint-Georges.
    if ("87686667","87682450") not in tracks:
        a, b = tracks["87686667","87683003"], tracks["87686006","87682450"]
        i = np.argmin(abs(np.linalg.norm(a-a[0],axis=1)-5000))
        j = np.argmin(np.linalg.norm(b-a[i],axis=1))
        tracks["87686667","87682450"] = append_track(a[:i+1], b[j:])

    # Continental Eurostar trips provide directed shapes. London trains use
    # the same LGV Nord out of Gare du Nord throughout this 65 km window.
    shapes = collections.defaultdict(list)
    for r in rows(euro, "shapes"):
        shapes[r["shape_id"]].append((int(r["shape_pt_sequence"]),r["shape_pt_lon"],r["shape_pt_lat"]))
    for key, seq in shapes.items():
        pts = world([p[1:] for p in sorted(seq)])
        if np.linalg.norm(pts[-1]-4088)<5000:
            pts = pts[::-1]
        if np.linalg.norm(pts[0]-4088)<5000:
            tracks["paris_nord",key] = pts
    shared = next(t["shape_id"] for t in rows(euro,"trips")
                  if t["route_id"]=="FRPNO-BEBMI" and t["shape_id"])
    tracks["paris_nord",""] = tracks["paris_nord",shared]
    return tracks


def running_time(m, fast):
    # Approximate progressively faster city throat, suburbs and open line.
    # Scale the profile to each published pair of stop times at playback.
    km = np.array([0,1.5,6,13,22,65])
    speed = np.array([45,90,120,155,280] if fast else [45,80,105,130,145])
    return np.interp(m, km*1000, np.r_[0, np.cumsum(np.diff(km)*3600/speed)])


def compile_feed(sncf, euro, output):
    calendars = [calendar(z) for z in (sncf,euro)]
    all_dates = [set().union(*s.values()) for s in calendars]
    first = dt.datetime.strptime(max(min(v) for v in all_dates), "%Y%m%d").date()
    epoch = first-dt.timedelta(days=1)  # yesterday's sleeper arrivals
    dates = [(epoch+dt.timedelta(days=i)).strftime("%Y%m%d") for i in range(61)]
    if not all(set(dates[1:]) <= values for values in all_dates):
        raise ValueError("Missing calendar days")
    tracks = corridors(euro)

    @functools.lru_cache(None)
    def approach(keys):
        points, at = None, [0.]
        for a,b in keys:
            part = tracks[a,b]
            points = part if points is None else append_track(points, part)
            line = LineString(points)
            at.append(line.length)
            if line.length >= LIMIT:
                line = substring(line, 0, LIMIT)
                break
        # Keep the true external stop name and times, but never plot that
        # station at the boundary. Its distance beyond the clip is estimated.
        over = max(0,at[-1]-LIMIT)
        at[-1] = line.length
        xy = np.array(line.coords)
        xy = xy[np.r_[True,np.linalg.norm(np.diff(xy,axis=0),axis=1)>.05]]
        return xy, np.array(at), over

    patterns = collections.defaultdict(list)
    counts = collections.Counter()
    coverage = np.zeros((61,4),dtype=int)
    geometry = {}
    missed = {}
    lost = np.zeros_like(coverage)
    for operator, z in enumerate((sncf,euro)):
        masks = {key:sum(1<<i for i,d in enumerate(dates) if d in days)
                 for key, days in calendars[operator].items()}
        stops = {}
        for r in rows(z,"stops"):
            key = r["stop_id"] if operator else r["stop_id"][-8:]
            name = r["stop_name"]
            if key.startswith("st_pancras_international"):
                name = "London St Pancras"
            stops[key] = HALLS.get(key,name)
        trips = {r["trip_id"]:r for r in rows(z,"trips") if masks.get(r["service_id"])}
        for key, header, records in groups(z,"stop_times"):
            if key not in trips:
                continue
            t = trips.pop(key)
            calls = sorted(records,key=lambda r:int(r[header.index("stop_sequence")]))
            ids = [r[header.index("stop_id")] for r in calls]
            brand = "Eurostar" if operator else ids[0].removeprefix("StopPoint:OCE")[:-9]
            if brand not in BRANDS:
                continue
            keys = ids if operator else [i[-8:] for i in ids]
            inbound = keys[-1] in HALLS
            if not inbound and keys[0] not in HALLS:
                continue
            number = int(t["trip_short_name" if operator else "trip_headsign"])
            mode = BRANDS[brand][0]
            source = keys[::-1] if inbound else keys
            hops = (("paris_nord", t["shape_id"]),) if operator else tuple(zip(source,source[1:]))
            try:
                xy, at, over = approach(hops)
            except KeyError as exc:
                if operator:
                    raise  # Eurostar supplies its own directed shapes
                missed[key] = exc.args[0]
                mask = masks[t["service_id"]]
                for i in range(61):
                    if mask & (1<<i):
                        lost[i,mode-5] += 1
                continue
            n = len(at)
            local = calls[-n:] if inbound else calls[:n]
            names = tuple(stops[k] for k in (keys[-n:] if inbound else keys[:n]))
            times = [(seconds(r[1]),seconds(r[2])) for r in local]
            start, end = times[0][1], times[-1][0]
            if not 0 < end-start <= 65535 or any(a>d or d>=b for (a,d),(b,_) in zip(times,times[1:])):
                raise ValueError((key,names,times))
            # Run up to the map boundary without braking at a fictitious stop.
            # Long non-stop legs use typical approach speeds instead of
            # distributing hours of running uniformly over the visible track.
            trim = 0
            fast = mode in (5,8)
            if over > 0:
                span = (times[1][0]-start) if inbound else (end-times[-2][1])
                near = running_time(at[-1],fast)-running_time(at[-2],fast)+15
                far = over*3.6/(270 if fast else 135)
                fraction = near/(near+far)
                # The Brussels geometry supplies only the shared LGV Nord
                # segment for London. Its total length has no bearing on
                # London running times. Likewise ignore overnight padding.
                if operator and not t["shape_id"] or brand=="INTERCITES de nuit":
                    visible = round(near)
                    fraction = 1
                else:
                    visible = round(min(near*1.25, max(near*.85, span*fraction)))
                trim = max(1, span-min(visible,round(span*min(1,fraction*1.18))))
                if trim >= span:
                    raise ValueError((key,span,trim))
            mask = masks[t["service_id"]]
            counts[mode,inbound] += 1
            for i in range(61):
                if mask & (1<<i):
                    coverage[i,mode-5] += 1
            pattern = (brand,inbound,stops[keys[0]],stops[keys[-1]],names,hops[:n-1])
            if pattern not in geometry:
                points = xy[::-1] if inbound else xy
                position = at[-1]-at[::-1] if inbound else at
                if np.any(np.diff(position)<=0):
                    raise ValueError(names)
                geometry[pattern] = (points,position)
            ticks = [t-start for pair in times[1:-1] for t in pair]
            patterns[pattern].append(pack("QIH IHH"+"H"*len(ticks),mask,start,end-start,number,
                                          trim if inbound else 0,0 if inbound else trim,*ticks))
        if trips:
            raise ValueError("Missing stop_times")
    print("Records by (mode, inbound)", counts)
    print("Daily services min/max",coverage[1:].min(axis=0),coverage[1:].max(axis=0))
    check_coverage(counts,coverage,lost,missed)
    with output.open("wb") as raw, gzip.GzipFile(filename="",fileobj=raw,mode="wb",mtime=0) as f:
        f.write(pack("4siBBH",b"LPT2",int(dates[0]),1,60,len(BRANDS)))
        for mode, label, colour in BRANDS.values():
            f.write(pack("Bi",mode,colour)+encode(label))
        f.write(pack("ii",len(patterns),sum(counts.values())))
        for p, records in patterns.items():
            brand, inbound, origin, destination, names, _ = p
            xy, at = geometry[p]
            f.write(pack("HHHB",list(BRANDS).index(brand),len(xy),len(at),inbound))
            f.write(encode(origin)+encode(destination))
            f.write(xy.astype("<f4").tobytes())
            for name, m in zip(names,at):
                f.write(encode(name)+pack("f",m))
            f.write(pack("i",len(records)))
            f.writelines(records)
    print(dates[1], dates[-1],len(patterns),"paths",sum(counts.values()),"records",output.stat().st_size,"bytes")
    return missed


def check_coverage(counts,coverage,lost,missed):
    # Reject a systemic failure even if the main Paris terminals are intact.
    # One missing trip ID can run every day, so also cap losses per mode/day.
    limit = min(10, (sum(counts.values())+len(missed))//1000)
    misses = collections.Counter(missed.values())
    if (len(counts)!=8 or np.any(coverage[1:].min(axis=0)<[90,70,3,30]) or
            len(missed)>limit or np.any(lost[1:]>np.maximum(1,(coverage[1:]+lost[1:])//20))):
        raise ValueError(f"Incomplete Paris rail timetable. Unmatched {misses}")
    if missed:
        print("Omitted SNCF trips without surveyed track:", missed, flush=True)


if __name__ == "__main__":
    if "--cached" not in sys.argv:
        download()
    temp = CACHE/"mainline.part"
    with zipfile.ZipFile(CACHE/"sncf.zip") as s, zipfile.ZipFile(CACHE/"eurostar.zip") as e:
        compile_feed(s,e,temp)
    temp.replace(OUT)
