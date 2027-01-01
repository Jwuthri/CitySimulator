"""Revisit the original 1,106 OSM/OpenFreeMap lane samples (ODbL) in player QA."""
import argparse
import csv
import math
from pathlib import Path
import re


def read(path):
    with path.open(encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def stage(folder, sites):
    folder.mkdir(parents=True, exist_ok=True)
    with (folder/"lane-sites.csv").open("w", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["check", "x", "z"])
        for row in sites:
            writer.writerow(["lane-avoided", row["x"], row["z"]])


def verify(folder, city, sites):
    log = (folder/"flight.log").read_text(errors="replace")
    assert f"Street audit passed city={city}" in log
    assert "Exception:" not in log and "Shader error" not in log
    counts = re.search(r"laneSamples=(\d+) footprintFlags=(\d+) avoided=(\d+) buildingFlags=(\d+)", log)
    assert counts and counts.groups()[1:] == ("0", "0", "0"), city
    results = read(folder/"lane-results.csv")
    assert len(sites) == len(results) == len({r["edge"] for r in results})
    for site, result in zip(sites, results):
        assert site["site"] == result["site"] and int(result["edge"]) >= 0
        assert math.hypot(*(float(site[k])-float(result[k]) for k in ("x", "z"))) < .12
        assert all(result[k] == "True" for k in ("centre", "body", "routable", "mesh")), (city, result)
        reference = (folder/"before"/f"{city}.city").is_file()
        for suffix in (".jpg", "-before.jpg") if reference else (".jpg",):
            jpeg = (folder/"lanes"/(site["site"]+suffix)).read_bytes()
            assert jpeg.startswith(b"\xff\xd8") and jpeg.endswith(b"\xff\xd9"), (city, site)
    return int(counts.group(1))


if __name__ == "__main__":
    cli = argparse.ArgumentParser()
    cli.add_argument("directory", type=Path)
    cli.add_argument("--stage", action="store_true", help="write probe coordinates before running -streetQA")
    args = cli.parse_args()
    baseline = read(Path(__file__).with_name("lane_sites.csv"))
    assert len(baseline) == 1106
    samples = 0
    for city in range(5, 12):
        sites = [r for r in baseline if int(r["city"]) == city]
        assert [int(r["site"]) for r in sites] == list(range(1, len(sites)+1))
        folder = args.directory/str(city)
        if args.stage:
            stage(folder, sites)
        else:
            samples += verify(folder, city, sites)
        print(city, len(sites), "staged" if args.stage else "clear")
    if not args.stage:
        print(len(baseline), "original sites and", samples, "current lane midpoints checked")
