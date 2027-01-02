#!/usr/bin/env python3
"""Offline acceptance checks for the packaged Paris emergency facilities."""
from collections import Counter
import json
from Maps.paris_hospitals import CENTER, NAMES, OUTPUT, km

raw = OUTPUT.read_bytes()
assert len(raw) < 2_000_000
data = json.loads(raw.decode("utf8"))
assert set(data) == {"source", "edition", "sites"}
assert all(isinstance(data[k], str) and data[k] for k in ("source", "edition"))
sites = data["sites"]
assert len({s["id"] for s in sites}) == len(sites)
assert len({(s["lat"], s["lon"]) for s in sites}) == len(sites)
counts = Counter()
hospitals = {}
for s in sites:
    assert set(s) == {"id", "name", "lat", "lon", "kind", "capacity", "pediatric", "emergency"} | ({"pediatricOnly", "samu", "smur"} if s["kind"] == "hospital" else set())
    assert isinstance(s["name"], str) and s["name"].strip()
    assert type(s["capacity"]) is int
    assert type(s["pediatric"]) is bool and type(s["emergency"]) is bool
    lat, lon = s["lat"], s["lon"]
    assert km((lat, lon), CENTER) <= 12
    op, key = s["id"].split("-", 1)
    counts[op] += 1
    if op == "finess":
        assert s["kind"] == "hospital" and s["emergency"] and s["name"] == NAMES[key]
        assert 0 < s["capacity"] < 200000
        hospitals[key] = s
    else:
        assert op in ("ratp", "sncf") and key == f"{lat:.6f}-{lon:.6f}"
        assert s["kind"] == "aed" and s["capacity"] == 0
        assert not s["emergency"] and not s["pediatric"]

assert hospitals.keys() == NAMES.keys()
assert counts["ratp"] >= 250 and counts["sncf"] >= 50
paris = {k: v for k, v in hospitals.items() if k.startswith("75")}
assert len(paris) == 14 and sum(s["capacity"] for s in paris.values()) == 875412
assert {k for k, v in paris.items() if v["pediatric"]} == {"750100109", "750100208", "750803454"}
assert all(type(s[k]) is bool for s in hospitals.values() for k in ("pediatricOnly", "samu", "smur"))
assert {s["name"] for s in hospitals.values() if s["samu"]} == {"Necker–Enfants malades", "Henri-Mondor", "Avicenne"}
assert sum(s["smur"] for s in hospitals.values()) == 11
assert {k for k, v in hospitals.items() if v["pediatricOnly"]} == {"750100109", "750100208", "750803454"}
assert sum(s["pediatric"] for s in hospitals.values()) == 12
assert sum(s["capacity"] for s in hospitals.values()) == 1857105
assert hospitals["940100043"]["capacity"] == 65861 + 34945
for fi, expected in [("750100018", (48.853, 2.351)), ("750100208", (48.846, 2.315)),
                     ("750803454", (48.879, 2.403)), ("750803447", (48.840, 2.274))]:
    s = hospitals[fi]
    assert km((s["lat"], s["lon"]), expected) < 0.2
print(f"PASS {len(sites)} sites, {dict(counts)}, 12 pediatric EDs, {len(raw)} bytes")
