"""Verify signed player logs and captures for all seven maps with -streetQA -heavyQA."""
from collections import Counter
import csv
import math
import re
import sys
from pathlib import Path

CITIES = {5: "Paris", 6: "San Francisco", 7: "New York", 8: "London",
          9: "Tokyo", 10: "Barcelona", 11: "Dubai"}


def record(log, prefix):
    rows = [line for line in log.splitlines() if line.startswith(prefix)]
    if len(rows) != 1:
        raise ValueError(f"Expected one {prefix} record, found {len(rows)}")
    return {k: int(v) for k, v in re.findall(r"(\w+)=(\d+)", rows[0])}


def verify(folder):
    failed = []
    with Path(__file__).with_name("heavy_sites.csv").open() as baseline:
        original = list(csv.DictReader(baseline))
    if len(original) != 551 or len({(r["city"], r["body"], r["edge"]) for r in original}) != 551:
        raise ValueError("Missing original passage probes")
    results = []
    for city, name in CITIES.items():
        path = folder / str(city)
        log = (path / "flight.log").read_text()
        if (f"Street audit passed city={city}" not in log or "Exception:" in log or
                "Bus match failed" in log or "Bus match missing" in log):
            failed.append(f"{name} player failure")
        schedule = record(log, f"Heavy timetable city={city} ")
        if schedule["breaks"] or schedule["missing"]:
            failed.append(f"{name} incomplete bus service")
        if schedule["hits"] or not schedule["routes"]:
            failed.append(f"{name} timetable")
        if schedule["routes"]:
            fit = record(log, "Bus street fit ")
            with (path / "coach-fit.csv").open() as data:
                shapes = list(csv.DictReader(data))
            if len(shapes) != fit["matched"] or any(
                not math.isfinite(float(row[field])) or float(row[field]) < 0
                for row in shapes for field in ("road", "average", "furthest")
            ):
                failed.append(f"{name} invalid bus measurements")
            if city == 11:
                express = [r for r in shapes if r["line"] == "E201"]
                if len(express) < 2 or any(float(r["furthest"]) > 125 for r in express):
                    failed.append("Dubai E201 crossing outside the 125 m corridor")
            if schedule["routes"] != fit["matched"]:
                failed.append(f"{name} unchecked bus path")
            if (fit["misses"] or fit["matched"] != fit["paths"] or not fit["links"] or
                    not schedule["samples"] or not schedule["driven"]):
                failed.append(f"{name} unmatched paths")
        print(name, schedule["routes"], "bus paths,", schedule["samples"], "sweeps")
        for body in ("truck", "coach"):
            drive = record(log, f"Heavy drive city={city} vehicle={body} ")
            bus = body == "coach"
            trips = record(log, f"Heavy passages city={city} bus={bus} ")
            if (drive["hits"] or trips["contacts"] or not drive["turns"] or
                    drive["intervals"] < drive["links"] or not trips["crossed"] or
                    trips["noEntry"] or trips["noExit"] or trips["narrow"] or
                    trips["spans"] != sum(trips[k] for k in ("crossed", "access", "noEntry", "noExit", "narrow"))):
                failed.append(f"{name} {body} clearance")
            print(f"  {body} {drive['turns']} turns, {trips['crossed']} through, "
                  f"{trips['access']} access, {trips['spans']} total")
            with (path / ("bus-sites.csv" if bus else "truck-sites.csv")).open() as file:
                rows = list(csv.DictReader(file))
            observed = {r["edge"]: r for r in rows}
            counts = Counter(r["status"] for r in rows)
            if (len(rows) != len(observed) or len(rows) != trips["spans"] or
                    any(r["vehicle"] != body for r in rows) or
                    counts["through"] != trips["crossed"] or
                    counts["reverse in"] + counts["reverse out"] != trips["access"]):
                failed.append(f"{name} {body} inconsistent passage report")
            for old in original:
                if old["city"] != str(city) or old["body"] != body:
                    continue
                # The grade solver can split a deck, shifting later edge IDs.
                candidates = [r for r in rows
                              if math.hypot(*(float(old[k])-float(r[k]) for k in ("x", "z"))) < .05
                              and math.hypot(*(float(old[k])-float(r[k]) for k in ("dx", "dz"))) < .003]
                if len(candidates) != 1:
                    failed.append(f"{name} {body} probe {old['edge']} moved or missing")
                    continue
                results.append(dict(old, current_edge=candidates[0]["edge"], outcome=candidates[0]["status"]))
            for kind in ("turn", "passage"):
                for i in range(3):
                    frame = path / f"{'bus' if bus else body}-{kind}-{i}.jpg"
                    if not frame.exists() or frame.stat().st_size < 4096:
                        failed.append(f"missing or empty {frame}")
        with (path / "heavy.csv").open() as file:
            if any(row["problem"] not in {"no onward link", "no approach", "no exit", "narrow"} for row in csv.DictReader(file)):
                failed.append(f"{name} contact log")
    with (folder / "regression.csv").open("w") as file:
        writer = csv.DictWriter(file, fieldnames=[*original[0], "current_edge", "outcome"])
        writer.writeheader()
        writer.writerows(results)
    print("Baseline movements", len(results), Counter(r["outcome"] for r in results))
    if len(results) != len(original):
        failed.append("Incomplete baseline retest")
    if any(r["outcome"] not in {"through", "reverse in", "reverse out"} for r in results):
        failed.append("Unresolved original covered movements")
    if failed:
        raise SystemExit("\n".join(failed))


if __name__ == "__main__":
    verify(Path(sys.argv[1]))
