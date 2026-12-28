"""Offline integrity check for a compiled Paris service day, independent of Unity."""
import json
import math
from pathlib import Path
import struct

root = Path(__file__).resolve().parents[2] / 'Assets/StreamingAssets/Regions'
catalogue = json.loads((root / 'ParisRail.json').read_text(encoding='utf-8'))
routes = [r['name'] for r in catalogue['routes']] + ['TER']
assert len(routes) == 32
with (root / 'ParisRegion.bin').open('rb') as db:
    def read(fmt):
        layout = struct.Struct('<' + fmt)
        return layout.unpack(db.read(layout.size))

    magic, hub_count, service_count, generated = read('IIII')
    assert magic == 0x50525331
    assert generated == 1 << routes.index('METRO 18')
    hubs, halls, names = [], set(), []
    for i in range(hub_count):
        x, z, length, hall = read('iiHB')
        hubs.append((x, z))
        names.append(db.read(length).decode('utf-8'))
        if hall:
            halls.add(i)
    trains, board = [], set()
    for i in range(service_count):
        line, n = read('BH')
        calls = [read('HiiB') for _ in range(n)]
        assert n >= 2 and line < len(routes)
        assert all(s < hub_count and 0 <= a <= d < 27*3600 for s, a, d, _ in calls)
        assert all(a[2] <= b[1] for a, b in zip(calls, calls[1:]))
        assert not calls[0][1] < 3*3600 <= calls[-1][2]
        if routes[line] == 'TER' and calls[0][0] in halls:
            board.add((names[calls[0][0]], names[calls[-1][0]], calls[0][2]//60 % 1440))
        trains.append((line, calls))
    for d in catalogue['board']:
        assert (d['origin'], d['destination'], d['minute']) in board, d

    count, = read('I')
    used = set()
    transfers = 0
    for i in range(count):
        n, = read('B')
        assert n in (2, 4)
        transfers += n == 4
        for j in range(n):
            t, a, b = read('HBB')
            line, calls = trains[t]
            used.add(line)
            assert a < b and calls[a][3] & 1 and calls[b][3] & 2
            station = calls[a][0]
            if j == 0:
                home = station
            else:
                gap = calls[a][2] - arrival
                if station != previous:
                    assert station in halls or previous in halls
                    assert gap >= 600 and math.dist(hubs[previous], hubs[station]) <= 230
                else:
                    assert gap >= 300
            previous, arrival = calls[b][:2]
        assert previous == home
    assert used == set(range(len(routes))) and db.read(1) == b''
print(f'{hub_count} hubs, {service_count} runs, {len(used)} services, {count} round trips, {transfers} with transfers')
