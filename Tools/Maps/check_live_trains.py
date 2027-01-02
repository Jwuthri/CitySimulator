"""Compare packed mainline trips and the local station geometry with both GTFS feeds."""
import collections
import datetime as dt
import gzip
import struct
import zipfile

import numpy as np

from live_trains import BRANDS, HALLS, CACHE, OUT, LIMIT, groups, rows, seconds, world


def verify(missed=None):
    omitted = dict(missed or {})
    data = gzip.decompress(OUT.read_bytes())
    offset = 0

    def read(fmt):
        nonlocal offset
        value = struct.unpack_from("<"+fmt, data, offset)
        offset += struct.calcsize("<"+fmt)
        return value

    def text():
        return read(str(read("H")[0])+"s")[0].decode()

    magic, day, start, last, count = read("4siBBH")
    assert magic == b"LPT2" and 0 < start < last < 64
    first = dt.datetime.strptime(str(day),"%Y%m%d").date()
    bits = {(first+dt.timedelta(days=i)).strftime("%Y%m%d"): 1<<i for i in range(last+1)}
    lines = [(read("Bi")[0], text()) for _ in range(count)]
    paths, records = read("ii")
    packed = collections.defaultdict(list)
    for _ in range(paths):
        line, n, calls, inbound = read("HHHB")
        mode, label = lines[line]
        origin, destination = text(), text()
        xy = np.frombuffer(data,dtype="<f4",count=n*2,offset=offset).astype(float).reshape(n,2)
        offset += 8*n
        length = np.r_[0.,np.cumsum(np.linalg.norm(np.diff(xy,axis=0),axis=1))]
        stations = [(text(),read("f")[0]) for _ in range(calls)]
        names, at = zip(*stations)
        assert 0 < length[-1] <= LIMIT+1 and abs(length[-1]-at[-1])<1 and at[0]==0
        assert min(np.diff(at))>0 and min(np.diff(length))>0
        coords = np.stack([np.interp(at,length,axis) for axis in xy.T],axis=1)
        assert np.linalg.norm(coords[-1 if inbound else 0]-4088)<5800
        assert (names[-1]==destination if inbound else names[0]==origin)
        for _ in range(read("i")[0]):
            mask, zero, duration, number, head, tail = read("QIHIHH")
            assert mask>0 and number>0 and head+tail<duration
            assert not (tail if inbound else head)
            ticks = (zero, *(zero+t for t in read(str((calls-2)*2)+"H")), zero+duration)
            assert ticks[0]+head<ticks[1] and ticks[-2]<ticks[-1]-tail
            assert min(np.diff(ticks))>=0
            packed[mode,label,number,mask,bool(inbound),ticks[-1 if inbound else 0]].append(
                (origin,destination,names,ticks,coords,head,tail))
    assert offset==len(data) and sum(map(len,packed.values()))==records

    totals = collections.Counter()
    errors = []
    overnight = 0
    for euro, file in enumerate(["sncf.zip","eurostar.zip"]):
        with zipfile.ZipFile(CACHE/file) as z:
            masks = collections.defaultdict(int)
            for r in rows(z,"calendar_dates"):
                if r["exception_type"]=="1":
                    masks[r["service_id"]] |= bits.get(r["date"],0)
            stops = {r["stop_id"]:r for r in rows(z,"stops")}
            trips = {r["trip_id"]:r for r in rows(z,"trips") if masks[r["service_id"]]}
            for key, header, g in groups(z,"stop_times"):
                if key not in trips:
                    continue
                trip = trips.pop(key)
                calls = sorted(g,key=lambda r:int(r[header.index("stop_sequence")]))
                ids = [r[header.index("stop_id")] for r in calls]
                codes = ids if euro else [s.split("-")[-1] for s in ids]
                inbound = codes[-1] in HALLS
                if not inbound and codes[0] not in HALLS:
                    continue
                brand = "Eurostar" if euro else ids[0].split("-")[0].split(":OCE")[-1]
                if brand not in BRANDS:
                    continue
                mode, label, _ = BRANDS[brand]
                number = int(trip["trip_short_name" if euro else "trip_headsign"])
                mask = masks[trip["service_id"]]
                times = [(seconds(r[header.index("arrival_time")]), seconds(r[header.index("departure_time")])) for r in calls]
                terminal_time = times[-1][0] if inbound else times[0][1]
                if not euro and key in omitted:
                    outward = codes[::-1] if inbound else codes
                    assert omitted.pop(key) in zip(outward,outward[1:]), (key,codes)
                    continue
                if terminal_time>=86400:
                    overnight += 1
                index = (mode,label,number,mask,inbound,terminal_time)
                stop_names = [HALLS.get(code,"London St Pancras" if code.startswith("st_pancras_international")
                                        else stops[k]["stop_name"]) for k,code in zip(ids,codes)]
                for item in packed[index]:
                    origin,destination,names,ticks,coords,head,tail = item
                    if origin!=stop_names[0] or destination!=stop_names[-1]:
                        continue
                    window = slice(-len(names),None) if inbound else slice(len(names))
                    if tuple(stop_names[window])!=names or tuple(t for pair in times[window] for t in pair)[1:-1]!=ticks:
                        continue
                    stations = world([(stops[k]["stop_lon"],stops[k]["stop_lat"]) for k in ids[window]])
                    valid = slice(1 if head else 0, -1 if tail else None)
                    for name,dist in zip(names[valid],np.linalg.norm(stations[valid]-coords[valid],axis=1)):
                        errors.append((round(dist),name))
                    packed[index].remove(item)
                    totals[mode,inbound]+=1
                    break
                else:
                    raise AssertionError((key,index,stop_names))
            assert not trips
    assert not omitted and not any(packed.values()) and len(totals)==8 and overnight>0
    print(f"Verified {records} timetable records on {paths} Paris approaches, including {overnight} after-midnight Paris calls.")
    for i,name in enumerate(["TGV","TER","Intercités","Eurostar"],5):
        print(name,totals[i,True],"arriving",totals[i,False],"departing")
    print("Largest station offsets (m)", sorted(set(errors),reverse=True)[:6])
    assert max(errors)[0]<650


if __name__=="__main__":
    verify()
