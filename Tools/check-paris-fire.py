#!/usr/bin/env python3
"""Offline package checks. Optionally repeat the independent OSM validation."""
import argparse
import json
import math
from Maps.paris_fire import OUTPUT, PARIS, SUBURBS


def require(condition, message):
    if not condition:
        raise ValueError(message)


def distance(site, lat, lon):
    # Local equirectangular approximation, metres.
    return math.hypot((site["lat"] - lat) * 111000, (site["lon"] - lon) * 73000)


def check_osm(path, sites):
    import osmium
    offsets = {}
    objects = osmium.FileProcessor(path).with_areas().with_filter(
        osmium.filter.TagFilter(("amenity", "fire_station")))
    for obj in objects:
        code = obj.tags.get("ref")
        if code not in sites or not obj.is_area():
            continue
        points = [node.location for ring in obj.outer_rings() for node in ring]
        lat = sum(point.lat for point in points) / len(points)
        lon = sum(point.lon for point in points) / len(points)
        offset = distance(sites[code], lat, lon)
        offsets[code] = min(offset, offsets.get(code, math.inf))
    require(offsets.keys() == sites.keys(), f"Missing OSM refs {sites.keys() - offsets.keys()}")
    require(max(offsets.values()) <= 150, f"Review OSM offsets {offsets}")
    print(f"{len(offsets)} matching OSM refs, maximum offset {max(offsets.values()):.1f} m")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--osm", help="Optional Île-de-France .osm.pbf (requires osmium)")
    args = parser.parse_args()
    data = json.loads(OUTPUT.read_text(encoding="utf-8"))
    expected = dict(source="BSPP", edition="2024", interventions=474053, fires=9147,
                    medicalShare=392309 / 474053, population=7000000)
    rows = data.pop("sites")
    require(data == expected, "Check BSPP annual figures")
    require(len(rows) == 55 and len(PARIS) == 24, "Unexpected station count")
    sites = {}
    for row in rows:
        code = row["id"][5:].upper()
        require(row["id"] == "bspp-" + code.lower() and code not in sites, "Invalid ID")
        require(set(row) == set("id name lat lon kind capacity pediatric emergency".split()),
                f"Unexpected fields at {code}")
        require(row["kind"] == "fire" and row["capacity"] == 0 and
                row["emergency"] is False and row["pediatric"] is False and
                row["name"].strip(), f"Invalid station data at {code}")
        require(distance(row, 48.857, 2.35) <= (6000 if code in PARIS else 12000),
                f"Out of range {code}")
        require(all(distance(row, s["lat"], s["lon"]) > 100 for s in sites.values()),
                f"Overlapping station {code}")
        sites[code] = row
    require(sites.keys() == PARIS | SUBURBS, "Unexpected roster")
    central = {key for key, site in sites.items() if distance(site, 48.857, 2.35) < 1500}
    require(central == {"ROUS", "SEVI", "POIS", "STHO", "COBI"}, "Central coverage changed")
    print(f"PASS {len(sites)} stations, {len(PARIS)} Paris, {len(central)} within 1.5 km")
    if args.osm:
        check_osm(args.osm, sites)


if __name__ == "__main__":
    main()
