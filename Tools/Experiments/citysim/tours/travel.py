"""Mode costs and time-binned road load. Distances use the simulator's projected metres."""

import numpy as np
from scipy.spatial import cKDTree

from ..activity.population import origins
from ..activity.rail import access
from ..gtfs.census import project
from ..streets import ROOT

ORIGIN = np.array([5310000, 60000])
SIDE = 128
N = SIDE * SIDE


def cells(x):
    v = np.clip(((x - ORIGIN) / 2000).astype("i4"), 0, SIDE - 1)
    return v[..., 0] * SIDE + v[..., 1]


class Roads:
    def __init__(self, path=ROOT / "roads.npz"):
        with np.load(path) as z:
            points = project(z["pos"])
            i = cells((points[z["src"]] + points[z["dst"]]) / 2)
            km = z["metres"] / 1000
            length = (
                km * np.maximum(0, z["lanes"].astype(float) - z["bus"]) * z["public"]
            )
            lanes = np.bincount(i, length, minlength=N)
            # Average free speed, including a signal/turn allowance.
            minutes = np.bincount(
                i,
                length * 60 / (0.85 * z["speed"]) + np.where(z["control"] > 0, 0.1, 0),
                minlength=N,
            )
        self.speed = np.clip(60 * (lanes + 0.5) / (minutes + 1), 16, 65)
        self.speed[lanes == 0] = 32
        # Half-hour vehicle-km capacity with a junction/peak-direction discount.
        self.capacity = np.maximum(750, lanes * 1200 * 0.5 * 0.38)

    def load(self, p, scale=1):
        car = (p["mode"] == 2) & (p["age"][p["person"]] > 0)
        a, b = origins(p)[car], p["destination"][car]
        minutes = p["depart"][car]
        duration = p["arrive"][car] - minutes
        dist = np.linalg.norm(b - a, axis=1) * 0.00125
        mass = p["mass"][p["person"][car]]
        volume = np.zeros((48, N))
        # Sample vehicle-km along each corridor, once per vehicle, including
        # the changing half-hour when a trip spans multiple periods.
        for t in (0.1, 0.3, 0.5, 0.7, 0.9):
            h = np.clip(((minutes + t * duration) // 30).astype(int), 0, 47)
            np.add.at(volume, (h, cells(a + (b - a) * t)), mass * dist / 5)
        ratio = (
            (0.6 * volume + 0.2 * np.roll(volume, 1, 0) + 0.2 * np.roll(volume, -1, 0))
            * scale
            / self.capacity
        )
        return (1 + 0.18 * np.minimum(1.9, ratio) ** 4).astype("f4")


class Travel:
    def __init__(self, service, roads, delay=None):
        self.s = service
        self.roads = roads
        self.load = np.ones((48, N))
        self.delay = (
            np.zeros_like(service.hourly) if delay is None else np.asarray(delay)
        )
        if self.delay.shape != service.hourly.shape or np.any(self.delay < 0):
            raise ValueError("Check gate delays")
        # Cache the three nearest candidates per 250 m cell. Compute actual
        # access lengths from endpoints after the lookup.
        v = np.arange(SIDE * 8)
        mesh = np.stack(np.meshgrid(v, v, indexing="ij"), axis=-1)
        self.near = (
            cKDTree(service.net.xy)
            .query(ORIGIN + 250 * (mesh + 0.5), k=3)[1]
            .astype("i4")
        )

    def gates(self, x):
        cell = np.clip(((x - ORIGIN) / 250).astype("i4"), 0, SIDE * 8 - 1)
        keys = self.near[cell[:, 0], cell[:, 1]]
        metres = np.linalg.norm(x[:, None] - self.s.net.xy[keys], axis=2)
        return keys, access(metres, self.s.net.connectors[keys])

    def rail(self, a, b, minute):
        i, first = self.gates(a)
        j, last = self.gates(b)
        hour = ((minute[:, None] + first) // 60).astype(int) % 24
        runs = self.s.hourly[i, hour]
        duration = self.s.minutes[i[:, :, None], j[:, None, :]]
        duration[i[:, :, None] == j[:, None, :]] = np.inf
        cost = (
            (duration + last[:, None, :]).min(2)
            + first
            + np.clip(60 / np.maximum(1, runs), 1, 25)
            + self.delay[i, hour]
        )
        cost[(runs == 0) | (first > 55) | (last.min(1)[:, None] > 55)] = np.inf
        best = np.argmin(cost, axis=1)
        row = np.arange(len(best))
        return cost[row, best], i[row, best], hour[row, best]

    def costs(self, a, b, minute):
        metres = np.linalg.norm(a - b, axis=1)
        x, y, z = cells(a), cells(b), cells((a + b) / 2)
        hour = np.clip(minute // 30, 0, 47).astype(int)
        traffic = (self.load[hour, x] + 2 * self.load[hour, z] + self.load[hour, y]) / 4
        speed = (
            self.roads.speed[x] + 2 * self.roads.speed[z] + self.roads.speed[y]
        ) / 4
        drive = 4 + metres * 0.075 / speed * traffic
        bus = 7 + metres * 0.0045 * (0.65 + 0.35 * traffic)
        rail = np.full(len(metres), np.inf)
        use = metres > 700
        rail[use] = self.rail(a[use], b[use], minute[use])[0]
        return np.column_stack(
            (metres * 1.22 / 74, 2 + metres / 210, drive, bus, rail)
        ).clip(1)


def choose(costs, prior, car, penalty=9):
    # A reservation keeps the car together on the entire home-to-home tour.
    utility = costs + penalty * (np.arange(5) != prior[:, None])
    utility[:, 2] = np.inf
    utility[prior != 1, 1] = np.inf
    utility[:, 3] += 3
    mode = utility.argmin(1)
    mode[car] = 2
    return mode, costs[np.arange(len(mode)), mode]
