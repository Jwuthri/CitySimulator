#!/usr/bin/env python3
"""Check a full Tidehaven player run and export the independently audited days."""
import argparse
import csv
import math
import re
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("log", type=Path)
parser.add_argument("--days", type=int, default=3650)
parser.add_argument("--residents", type=int, choices=(1000000,5000000), default=1000000)
parser.add_argument("--progress", action="store_true", help="Allow an unfinished log for monitoring")
parser.add_argument("--require-saves", action="store_true", help="Check both post-run reloads and the restored clock")
args = parser.parse_args()
daily, audits, samples = {}, {}, {}
summary = ""
finished = False
opening = 0
seats = None
metal_errors = 0
reloads = []
restored_day = None
for line in args.log.read_text(errors="replace").splitlines():
    # Some native Metal diagnostics leave this prefix on the next Unity line.
    line = line.removeprefix("(null)")
    if "Metal: Error" in line:
        metal_errors += 1
    if re.search(r"Exception:|Native Crash Reporting|Shader error|ERROR:|Invalid booking|Seat overlap", line):
        raise SystemExit(line)
    if line.startswith("Scale start "):
        opening = int(line.split()[2])
    if line.startswith("Night summary "):
        summary = line
    if line.startswith("Scale finished"):
        finished = True
    if line.startswith("Scale reload "):
        reloads.append({k:int(v) for k,v in re.findall(r"(\w+)=(\d+)", line)})
    if line.startswith("Scale saves passed day="):
        restored_day = int(line.split("=")[1])
    checked = re.match(r"QA .* checked (\d+) seat reservations without overlap, (\d+) unassigned", line)
    if checked:
        seats = tuple(map(int, checked.groups()))
    if line.startswith("Night verified "):
        parts = line.split()
        day = int(parts[3])
        if day in audits:
            raise SystemExit(f"Duplicate audit on day {day}")
        if day != len(daily) or seats is None:
            raise SystemExit(f"Missing day or seat check at day {day}")
        if sum(seats) != int(daily[day]["tickets"]) or seats[1] != int(daily[day]["missed"]):
            raise SystemExit(f"Inconsistent reservation counts at day {day}")
        seats = None
        audits[day] = dict(approval=int(parts[5]), memoryMiB=int(parts[7]))
    if not line.startswith(("Night day=", "Care day=", "Economy day=", "Finances day=", "Competition day=", "Labor day=", "Lease audit day=")):
        continue
    values = dict(re.findall(r"(\w+)=(-?\d+(?:\.\d+)?)", line))
    day = int(values.pop("day"))
    if line.startswith("Night"):
        if day != len(daily)+1:
            raise SystemExit(f"Nonconsecutive date {day}")
        if int(values["missed"]) > int(values["tickets"]):
            raise SystemExit(f"Impossible missed-leg count at day {day}")
        daily[day] = values
    else:
        # 'jobs' on the economy record means positions, on the frame log it means workers.
        if "jobs" in values:
            values["positions"] = values.pop("jobs")
        samples.setdefault(day, {}).update(values)

if opening != args.residents or not daily:
    raise SystemExit(f"Expected {args.residents} residents at opening and at least one complete day")
end = len(daily)
required = sorted(set(range(30, args.days+1, 30)) | {args.days})
if not args.progress and (end != args.days or not finished or
                         sorted(audits) != required or f" days {args.days} " not in summary):
    raise SystemExit(f"Incomplete run at day {end}, {len(audits)} audits")
if args.require_saves and not args.progress:
    if [r.get("day") for r in reloads] != [end, end+1] or restored_day != end+2:
        raise SystemExit("Expected autosave, manual save and a day of play after reload")
    for key, source in (("pop", "pop"), ("workers", "jobs"), ("tickets", "tickets")):
        if reloads[0].get(key) != int(daily[end][source]):
            raise SystemExit(f"Autosave {key} differs from day {end}")
    print(f"Reloaded days {end} and {end+1}, verified restored day {restored_day}")
intervals = sum(int(v["frames"])+1 for v in daily.values())
slow = sum(int(v["over"]) for v in daily.values())
worst = max(float(v["peak"]) for v in daily.values())
if summary:
    measured = re.search(r"intervals (\d+) .* max ([\d.]+) over100 (\d+)", summary)
    if not measured or (int(measured[1]),float(measured[2]),int(measured[3])) != (intervals,worst,slow):
        raise SystemExit("Nightly frame counts or peak do not match the run summary")
print(f"{slow} intervals at least 100 ms out of {intervals}, "
      f"{sum(int(v['over'])>0 for v in daily.values())} affected nights, worst {worst:.1f} ms")
fields = "day pop employed positions jobless frozen orders cash reserve debt income rent price savings equity households burdened homeless tickets missed routine urgent critical overdue oldestMin approval memoryMiB".split()
rows = []
if any("exits" in samples.get(day, {}) for day in audits):
    fields.extend(["exits", "displaced"])
if any("seekers" in samples.get(day, {}) for day in audits):
    fields.extend("seekers resting distant openings trained senior wages".split())
if any("temporary" in samples.get(day, {}) for day in audits):
    fields.extend("temporary noUnit arrears lowBudget other".split())
for day, audit in audits.items():
    row = dict(day=day, **daily[day])
    snapshot = samples.get(day, {})
    if row["pop"] != snapshot.get("pop") or row["cash"] != snapshot.get("treasury") or row["jobs"] != snapshot.get("employed"):
        raise SystemExit(f"Day {day} economy, population or treasury mismatch")
    row.update(snapshot)
    row.update(audit)
    if "temporary" in row:
        total = sum(int(row[key]) for key in ("noUnit", "arrears", "lowBudget", "other"))
        if total != int(row["temporary"]) or total != int(row["homeless"]):
            raise SystemExit(f"Temporary housing totals disagree on day {day}")
    if "seekers" in row and int(row["seekers"]) + int(row["resting"]) != int(row["jobless"]):
        raise SystemExit(f"Job seekers and resting workers disagree with ledger on day {day}")
    if int(row.get("distant", 0)) > int(row.get("seekers", 0)):
        raise SystemExit(f"More distant job seekers than total seekers on day {day}")
    if int(row.get("homeless", 0)) > int(row.get("households", 0)):
        raise SystemExit(f"More displaced households than households on day {day}")
    missing = set(fields) - row.keys()
    if missing:
        raise SystemExit(f"Missing fields at day {day}: {sorted(missing)}")
    rows.append({key: row[key] for key in fields})
if not args.progress:
    with args.log.with_suffix(".csv").open("w", newline="") as output:
        writer = csv.DictWriter(output, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)
    timings = ["day","pop","jobs","total","frames","peak","over","peakFrame","peakPoll","peakReplay",
               "pollMax","replayMax","traffic","lodging","streetWait","queue","review",
               "peakGC","slowGC","streetReady","responses"]
    with args.log.with_suffix(".timings.csv").open("w", newline="") as output:
        writer = csv.DictWriter(output, fieldnames=timings, extrasaction="ignore")
        writer.writeheader()
        writer.writerows(dict(day=day, **values) for day,values in daily.items())
print(f"{end} days, {len(rows)} audits, {sum(int(d['missed']) for d in daily.values()) / max(1,sum(int(d['tickets']) for d in daily.values())):.2%} missed legs")
if "slowGC" in daily[1]:
    print("Slow intervals with a GC collection", sum(int(d["slowGC"]) for d in daily.values()))
    print("Streamed weekly reviews", sum("review" in d for d in daily.values()))
for weekly, name in ((True, "Moving days"), (False, "Other days")):
    totals = sorted(float(v["total"]) for d,v in daily.items() if (d%7 == 0) == weekly)
    if totals:
        print(f"{name} {len(totals)}, median {totals[len(totals)//2]} ms, p95 {totals[math.ceil(len(totals)*.95)-1]} ms")
for field in ("pop", "jobs", "total", "peak", "queue", "moves", "accountsWait", "lodging", "pollMax", "replayMax", "traffic"):
    values = [(float(d[field]), day) for day, d in daily.items() if field in d]
    if not values:
        continue
    ranked = sorted(values)
    print(f"{field}: min {ranked[0]}, median {ranked[len(ranked)//2][0]}, p95 {ranked[math.ceil(len(ranked)*.95)-1][0]}, max {ranked[-1]}, last {values[-1][0]}")
if rows:
    # All changes on review dates, including ordinary hiring and separations.
    # The competition counters in the audit CSV isolate the actual exits.
    reviews = [(int(daily[d]["jobs"])-int(daily[d-1]["jobs"]), d) for d in range(56, end+1, 7)]
    if reviews:
        delta, day = min(reviews)
        print(f"{len(reviews)} weekly review dates from day 56, net employment change {sum(v for v, _ in reviews):+}, lowest {delta:+} on day {day}")
    print("Max overdue at audit", max(int(r["overdue"]) for r in rows), "peak allocated MiB", max(r["memoryMiB"] for r in rows))
    print(rows[-1])
if summary:
    print(summary)
if metal_errors:
    raise SystemExit(f"{metal_errors} Metal errors. Rendering failed independently of simulation checks.")
