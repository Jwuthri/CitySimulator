"""Verify signed player logs and captures for all seven maps with -streetQA -heavyQA."""
import csv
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
    for city, name in CITIES.items():
        path = folder / str(city)
        log = (path / "flight.log").read_text()
        if (f"Street audit passed city={city}" not in log or "Exception:" in log or
                "Bus match failed" in log or "Bus match missing" in log):
            failed.append(f"{name} player failure")
        schedule = record(log, f"Heavy timetable city={city} ")
        if schedule["hits"] or (city in (5, 6, 7, 8, 11) and not schedule["routes"]):
            failed.append(f"{name} timetable")
        if schedule["routes"]:
            fit = record(log, "Bus street fit ")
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
                    trips["spans"] != sum(trips[k] for k in ("crossed", "noEntry", "noExit", "narrow"))):
                failed.append(f"{name} {body} clearance")
            print(f"  {body} {drive['turns']} turns, {trips['crossed']}/{trips['spans']} through movements")
            for kind in ("turn", "passage"):
                for i in range(3):
                    frame = path / f"{'bus' if bus else body}-{kind}-{i}.jpg"
                    if not frame.exists() or frame.stat().st_size < 4096:
                        failed.append(f"missing or empty {frame}")
        with (path / "heavy.csv").open() as file:
            if any(row["problem"] not in {"no onward link", "no approach", "no exit", "narrow"} for row in csv.DictReader(file)):
                failed.append(f"{name} contact log")
    if failed:
        raise SystemExit("\n".join(failed))


if __name__ == "__main__":
    verify(Path(sys.argv[1]))
