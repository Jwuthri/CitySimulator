"""Synthetic infrastructure stress tests, in 15 minute local time slots."""

from dataclasses import dataclass
from heapq import heappop, heappush
from types import SimpleNamespace

import numpy as np
from scipy.spatial import cKDTree

from ..gtfs.census import project


@dataclass(frozen=True)
class Shock:
    zone: str = "75112"
    start: int = 17 * 60
    end: int = 20 * 60
    loss: float = 1.0
    closure: int = -1

    def validate(self, codes, count):
        if (
            self.zone not in codes
            or not 0 <= self.start < self.end <= 1440
            or self.start % 15
            or self.end % 15
        ):
            raise ValueError("Choose a zone and a same-day interval on quarter hours")
        if not 0 <= self.loss <= 1 or not -1 <= self.closure < count:
            raise ValueError(
                "Check the fractional capacity loss or directed closure edge"
            )


def loads(occ):
    # kW per present resident, plus a standing load.
    active = occ.copy()
    active[:, :, 6] = 0
    demand = active @ np.array([0.44, 1.15, 0.60, 0.88, 0.84, 0.81, 0, 0.44])
    return demand + 0.25 * active.sum(axis=2).mean(axis=1, keepdims=True)


def grid(demand, neighbors, area, shock, actions):
    """Protection model. A failed primary can overload two ties. A tripped
    recipient isolates for four slots before reclosing. No recursive backfeed."""
    rating = np.maximum(1, demand.max(axis=1) * 1.12)
    available = np.broadcast_to(rating[:, None], demand.shape).copy()
    s = slice(shock.start // 15, shock.end // 15)
    available[area, s] *= 1 - shock.loss
    if "reserve" in actions:
        available[area, s] += rating[area] * 0.55
    off = np.zeros_like(demand, dtype=bool)
    age = np.zeros_like(demand, dtype="i4")
    for t in range(s.start, s.stop):
        deficit = max(0, demand[area, t] - available[area, t])
        if deficit <= 0:
            continue
        # Conventional ties try to take half of the unmet load each.
        # A sectionalizer prevents either transfer from exceeding spare capacity.
        covered = 0.0
        for j in neighbors[area]:
            if off[j, t]:
                continue
            transfer = deficit / len(neighbors[area])
            spare = max(0, rating[j] - demand[j, t])
            if "isolate" in actions:
                transfer = min(spare, transfer)
            if transfer > spare:
                off[j, t : t + 4] = True
            else:
                covered += transfer
        if covered + 1e-6 < deficit:
            off[area, t] = True
    for t in range(off.shape[1]):
        age[:, t] = off[:, t] * (1 + (age[:, t - 1] if t else 0))
    dark = off.copy() if "signals" not in actions else np.zeros_like(off)
    water = age > (16 if "water" in actions else 2)
    restricted = (age > (16 if "hospital" in actions else 1)) | water
    return SimpleNamespace(
        off=off, dark=dark, age=age, water=water, restricted=restricted
    )


def incidents(occ, centers, seed):
    """Common emergency calls across branches. Synthetic catchments and crews."""
    rng = np.random.default_rng(seed)
    present = occ.sum(axis=2) - occ[:, :, 6]
    zones = np.flatnonzero(present.max(axis=1) >= 45000)
    if not len(zones):
        zones = np.array([present.sum(axis=1).argmax()])
    xy = project(centers)
    distance, service = cKDTree(xy[zones]).query(xy)
    size = np.bincount(service, weights=present.mean(axis=1))
    calls = rng.poisson(present * 0.00046 / 96)
    z, t = np.divmod(np.repeat(np.arange(calls.size), calls.ravel()), 96)
    time = t * 900 + rng.integers(900, size=len(z))
    order = time.argsort(kind="stable")
    z = z[order]
    return SimpleNamespace(
        zone=z,
        hub=zones,
        service=service,
        base=np.ceil(240 + distance / 12).astype(int),
        time=time[order],
        crew=np.maximum(1, np.ceil(size / 31000)).astype(int),
        beds=np.maximum(2, np.ceil(size / 13000)).astype(int),
        severity=rng.choice(3, len(z), p=[0.12, 0.35, 0.53]),
        duration=rng.integers(2700, 10800, size=len(z)),
    )


def response(calls, system, stats, actions):
    """Dispatch in call order. Staffed treatment places vary with shifts,
    water and backup power. Occupied beds stay occupied during an outage."""
    c = calls
    impedance = 1 + np.minimum(3, stats[:, :, 0] / np.maximum(1, stats[:, :, 5]))
    hubs = c.service[c.zone]
    events = [[] for _ in c.hub]
    response_time = np.zeros(len(c.time), dtype="i4")
    wait = np.zeros_like(response_time)
    extra = "crews" in actions
    fleet = [
        [0] * (int(n) + int(extra and system.off[h].any()))
        for n, h in zip(c.crew, c.hub)
    ]
    for i, when in enumerate(c.time):
        z = c.zone[i]
        k = hubs[i]
        go = max(when, heappop(fleet[k]))
        drive = int(c.base[z] * impedance[z, min(23, go // 3600)])
        response_time[i] = go - when + drive
        hospital = go + 2 * drive + 480
        heappush(fleet[k], hospital + 720)
        heappush(events[k], (hospital, i))
    for k, pending in enumerate(events):
        queue = []
        occupied = []
        t = 0
        h = c.hub[k]
        while pending or queue:
            if not queue:
                t = max(t, pending[0][0])
            while pending and pending[0][0] <= t:
                at, i = heappop(pending)
                heappush(queue, (c.severity[i], at, i))
            while occupied and occupied[0] <= t:
                heappop(occupied)
            level = 0.72 if t % 86400 < 7 * 3600 or t % 86400 >= 22 * 3600 else 1.0
            if t < 86400 and system.restricted[h, t // 900]:
                level *= 0.45
            cap = max(1, int(c.beds[k] * level))
            if len(occupied) >= cap:
                t = min(occupied[0], 900 * (1 + t // 900))
            else:
                _, at, i = heappop(queue)
                wait[i] = t - at
                heappush(occupied, t + c.duration[i])
    return response_time, wait


def consequences(pop, occ, c, system, stats, actions):
    a, w = response(c, system, stats, actions)
    present = occ.sum(axis=2) - occ[:, :, 6]
    energy = present * system.off
    water = present * system.water
    lost = occ[:, :, 1] * system.off
    housing = occ[:, :, 0] * (system.age >= 8)
    # Screening proxy only. Excludes cruising emissions.
    idle = (stats[:, :, 0] + stats[:, :, 3]) * pop.unit
    zone = {
        "blackout": energy.sum(1) / 4,
        "water": water.sum(1) / 4,
        "work": lost.sum(1) / 4,
        "housing": housing.sum(1) / 4,
        "school": (occ[:, :, 2] * system.off).sum(1) / 4,
        "idle_kg": idle.sum(1) * 1.8 / 3600,
        "medical": np.bincount(c.zone, weights=(a + w) / 3600, minlength=len(occ)),
    }
    total = {k: round(float(v.sum()), 2) for k, v in zone.items()}
    total.update(
        areas=int(system.off.any(axis=1).sum()),
        calls=len(a),
        ambulance_p90=round(float(np.percentile(a, 90) / 60), 2),
        care_p90=round(float(np.percentile(w, 90) / 60), 2),
        urgent_late=int(((c.severity == 0) & (a + w > 1800)).sum()),
    )
    return total, zone, a, w
