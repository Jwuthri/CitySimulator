"""Offline integrity checks for the packaged drainage snapshots."""
import gzip
import json
import math
import struct
from collections import Counter
from drainage import Kind, osm_kind, out, regions


def check(city):
    file = out / f'Drainage{city}.bin'
    if city == 11:
        assert not file.exists(), 'Recheck Dubai coverage and update the snapshot tests'
        return
    counts = Counter()
    sources = set()
    names = set()
    with gzip.open(file, 'rb') as stream:
        magic, world, n = struct.unpack('<4sII', stream.read(12))
        assert magic == b'DRN1' and world == city and 0 < n <= 500000
        for _ in range(n):
            k, src, x, z, u, v, length = struct.unpack('<BBffffB', stream.read(19))
            label = stream.read(length).decode()
            assert label and len(label.encode()) == length
            if city == 5 and src == 0:
                names.add(label)
            kind = Kind(k)
            for c in x, z, u, v:
                assert math.isfinite(c) and abs(c - 4088) <= (11400 if city == 5 else 4095)
            assert (kind >= Kind.Access) == (x == u and z == v)
            if src == 1:
                assert kind == {'UN': Kind.Combined, 'EU': Kind.Sewer, 'EP': Kind.Storm}[label[:2]]
            if src in (2, 3):
                assert kind == Kind.Inlet
            sources.add(src)
            counts[kind] += 1
        assert not stream.read(1)
    assert sources == {5: {0, 1}, 6: {0, 2}, 7: {0, 3}, 12: {4}}.get(city, {0})
    if city == 5:
        assert {'Collecteur Pascal', 'Siphon Concorde', 'Collecteur de Clichy'} <= names
        assert counts[Kind.Access] == 9 and counts[Kind.Inlet] == 70 and counts[Kind.Unknown] == 190
    if city in (6, 7):
        assert counts[Kind.Inlet] > 10000
    if city == 12:
        assert counts[Kind.Access] > 80000 and counts[Kind.Combined] > 20000
    print(regions[city][0], n, 'records verified')


def check_rain():
    storms = json.loads((out / 'StormRain.json').read_text())['storms']
    assert sorted(s['city'] for s in storms) == sorted(k for k in regions if (out / f'Drainage{k}.bin').exists())
    for s in storms:
        assert s['source'] and s['start'] > 0 and s['minutes'] in (6, 30, 60)
        assert len(s['gauges']) == (4 if s['city'] == 5 else 1)
        for gauge in s['gauges']:
            mm = gauge['mm']
            assert len(mm) * s['minutes'] == 180 and max(mm) > 0 and all(0 <= v <= 200 for v in mm)
        if s['city'] == 5:
            assert s['start'] == 1778418000 and s['minutes'] == 6
            assert sorted(round(sum(g['mm']), 1) for g in s['gauges']) == [7.8, 16.5, 31.1, 33.5]
            assert all(48.7 < g['lat'] < 49 and 2 < g['lon'] < 2.6 for g in s['gauges'])
    print(len(storms), 'three-hour rain series verified')


if __name__ == '__main__':
    check_rain()
    for cover in ('telecom', 'water', 'gas', 'power'):
        assert osm_kind({'man_made': 'manhole', 'manhole': cover}, True) is None
    assert osm_kind({'man_made': 'manhole'}, True) == Kind.Unknown
    assert osm_kind({'manhole': 'sewer'}, True) == Kind.Access
    assert osm_kind({'manhole': 'drain'}, True) == Kind.Inlet
    assert osm_kind({'waterway': 'drain'}, False) == Kind.Channel
    assert osm_kind({'waterway': 'drain', 'tunnel': 'culvert'}, False) == Kind.Culvert
    assert osm_kind({'man_made': 'pipeline', 'substance': 'water'}, False) is None
    for i in regions:
        check(i)
