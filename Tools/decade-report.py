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
parser.add_argument("--progress", action="store_true", help="Allow an unfinished log for monitoring")
args = parser.parse_args()
daily, audits, samples = {}, {}, {}
summary = ""
finished = False
opening = 0
seats = None
metal_errors = 0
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
    if not line.startswith(("Night day=", "Care day=", "Economy day=", "Finances day=")):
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

if opening != 1000000 or not daily:
    raise SystemExit("Expected a million-resident opening and at least one complete day")
end = len(daily)
required = sorted(set(range(30, args.days+1, 30)) | {args.days})
if not args.progress and (end != args.days or not finished or
                         sorted(audits) != required or f" days {args.days} " not in summary):
    raise SystemExit(f"Incomplete run at day {end}, {len(audits)} audits")
fields = "day pop employed positions jobless frozen orders cash reserve debt income rent price savings equity households burdened homeless tickets missed routine urgent critical overdue oldestMin approval memoryMiB".split()
rows = []
for day, audit in audits.items():
    row = dict(day=day, **daily[day])
    snapshot = samples.get(day, {})
    if row["pop"] != snapshot.get("pop") or row["cash"] != snapshot.get("treasury") or row["jobs"] != snapshot.get("employed"):
        raise SystemExit(f"Day {day} economy, population or treasury mismatch")
    row.update(snapshot)
    row.update(audit)
    missing = set(fields) - row.keys()
    if missing:
        raise SystemExit(f"Missing fields at day {day}: {sorted(missing)}")
    rows.append({key: row[key] for key in fields})
if not args.progress:
    with args.log.with_suffix(".csv").open("w", newline="") as output:
        writer = csv.DictWriter(output, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)
print(f"{end} days, {len(rows)} audits, {sum(int(d['missed']) for d in daily.values()) / max(1,sum(int(d['tickets']) for d in daily.values())):.2%} missed legs")
for field in ("pop", "jobs", "total", "peak", "moves", "accountsWait", "lodging"):
    values = [(float(d[field]), day) for day, d in daily.items() if field in d]
    if not values:
        continue
    ranked = sorted(values)
    print(f"{field}: min {ranked[0]}, median {ranked[len(ranked)//2][0]}, p95 {ranked[math.ceil(len(ranked)*.95)-1][0]}, max {ranked[-1]}, last {values[-1][0]}")
if rows:
    print("Max overdue at audit", max(int(r["overdue"]) for r in rows), "peak allocated MiB", max(r["memoryMiB"] for r in rows))
    print(rows[-1])
if summary:
    print(summary)
if metal_errors:
    raise SystemExit(f"{metal_errors} Metal errors. Rendering failed independently of simulation checks.")
