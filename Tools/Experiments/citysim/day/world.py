"""Read a frozen regional day. Each new intervention starts from the same inputs."""

import hashlib
import tempfile
from pathlib import Path
from types import SimpleNamespace

import numpy as np
from scipy.spatial import cKDTree

from ..gtfs import TransitNetwork
from ..gtfs.census import digest, project
from ..streets import ROOT
from ..streets.routing import roads
from ..streets.traffic import read
from . import DATA
from .build import SOURCE, morning
from .population import people, schedule, vehicles
from .services import Shock, consequences, grid, incidents, loads
from .traffic import geometry, simulate
from .transit import Timetable

COST = {
    "signals": 4,
    "water": 2,
    "hospital": 3,
    "crews": 2,
    "isolate": 5,
    "reserve": 8,
    "retime": 3,
}
LABEL = {
    "signals": "Keep signals powered",
    "water": "Back up water pumps",
    "hospital": "Extend hospital power",
    "crews": "Stage response crews",
    "isolate": "Protect neighboring feeders",
    "reserve": "Add reserve supply",
    "retime": "Extend north–south green",
}


class World:
    def __init__(self, output, seed=42):
        self.folder = Path(output)
        self.folder.mkdir(parents=True, exist_ok=True)
        if any(self.folder.iterdir()):
            raise FileExistsError("Choose a fresh experiment directory")
        returns = read(DATA / "returns.npz")
        if str(returns.branch) != digest(ROOT / "impact/people.npz"):
            raise ValueError("Rebuild directed return routes for this branch")
        with TransitNetwork() as n:
            p, b, paths = morning(n)
            self.pop = people(p, b, returns, seed)
            self.transit = Timetable(n, p, b, seed)
            self.meta = {
                "service": p.meta["day"],
                "paths": paths,
                "timetable": n.meta["sha256"],
                "source": SOURCE,
                "population_source": digest(DATA / "ensemble.zip"),
                "seed": seed,
                "branch": str(returns.branch),
                "pm_bus": self.transit.coverage,
            }
            # Transit replay needs only arrays, no further database queries.
        del p
        pop = self.pop
        np.save(self.folder / "people.npy", pop.person)
        np.save(self.folder / "anchor.npy", pop.anchor)
        np.save(self.folder / "local.npy", pop.local)
        self.drivers, self.shoppers, self.cars = vehicles(
            pop, read(ROOT / "driving.npz"), returns, b
        )
        del b, returns
        r = roads()
        self.geometry = geometry(r, pop.unit)
        self.reserved = r.bus
        centers = cKDTree(project(pop.centers))
        self.neighbors = centers.query(project(pop.centers), k=3)[1][:, 1:]
        self.zone = centers.query(project(r.pos[r.dst]))[1].astype("i4")
        # Reuse expensive assignments across independent budgets and objectives.
        # Include the exact generated vehicles, road attributes and kernel source.
        fingerprint = hashlib.sha256(
            Path(__file__).with_name("traffic.py").read_bytes()
        )
        for field in (*self.cars, *self.geometry, self.zone):
            fingerprint.update(np.ascontiguousarray(field))
        self.cache = DATA / "cache" / fingerprint.hexdigest()
        self.cache.mkdir(parents=True, exist_ok=True)
        self.memo = {}
        self.healthy = self.move(
            np.zeros((len(pop.codes), 96), bool), np.full(len(pop.codes), 40, "i4")
        )
        self.demand = loads(self.healthy.occ)
        self.calls = incidents(self.healthy.occ, pop.centers, seed + 300)

    def move(self, dark, split, edge=-1, start=0, end=0):
        key = hashlib.sha256(
            dark.tobytes() + split.tobytes() + str((edge, start, end)).encode()
        ).hexdigest()[:16]
        if key in self.memo:
            return self.memo[key]
        print("Loading 24 hours of roads", key, flush=True)
        saved = self.cache / (key + ".npz")
        if saved.exists():
            with np.load(saved, allow_pickle=False) as z:
                dep, arr, delay, stats, used = (
                    z[k] for k in ("dep", "arr", "delay", "stats", "used")
                )
        else:
            dep, arr, delay, count, stats = simulate(
                *self.cars, *self.geometry, self.zone, dark, split, edge, start, end
            )
            used = count > 0
            np.divide(delay, count, out=delay, where=used)
            with tempfile.TemporaryDirectory(dir=self.cache) as folder:
                part = Path(folder) / "roads.npz"
                np.savez_compressed(
                    part, dep=dep, arr=arr, delay=delay, stats=stats, used=used
                )
                part.replace(saved)
        if not self.memo:
            self.reference = delay
            change = None
        else:
            # No observations on a road in a given hour is not evidence
            # of faster buses. Hold those times to the timetable.
            change = np.where(used, delay - self.reference, 0.0)
        log = {
            "car_trips": int((dep < 86400).sum()) * self.pop.unit,
            "drive_hours": round(float((arr - dep).sum()) * self.pop.unit / 3600, 2),
            "car_p95": round(float(np.percentile(arr - dep, 95)) / 60, 2),
            "car_p99": round(float(np.percentile(arr - dep, 99)) / 60, 2),
            "spill_hours": round(float(stats[:, :, 1].sum()) * self.pop.unit / 3600, 2),
            "overflows": int(stats[:, :, 2].sum()),
            "crossings": int(stats[:, :, 4].sum()),
            "dark_crossings": int(stats[:, :, 6].sum()) * self.pop.unit,
        }
        print(log, flush=True)
        commute, log["peaks"] = self.transit.run(self.reserved, change)
        actual, occ, trips = schedule(
            self.pop, (self.drivers, self.shoppers, dep, arr), commute
        )
        np.save(self.folder / (key + ".npy"), actual)
        log.update(
            trips=int(trips[:, :, 1].sum()),
            travel=round(float(trips[:, :, 2].sum()) / 3600, 2),
            stranded=int(trips[:, :, 3].sum()),
            income_minutes=(
                trips[:, :, 2].sum(0) / np.maximum(1, trips[:, :, 0].sum(0)) / 60
            )
            .round(4)
            .tolist(),
        )
        self.memo[key] = SimpleNamespace(
            key=key, log=log, occ=occ, stats=stats, trips=trips
        )
        return self.memo[key]

    def run(self, shock=None, actions=()):
        if shock is None:
            shock = Shock(loss=0)
        shock.validate(self.pop.codes, len(self.zone))
        actions = tuple(sorted(actions))
        if len(set(actions)) != len(actions) or set(actions) - set(COST):
            raise ValueError("Choose distinct supported interventions")
        j = self.pop.codes.index(shock.zone)
        system = grid(self.demand, self.neighbors, j, shock, actions)
        split = np.full(len(self.pop.codes), 40, "i4")
        if "retime" in actions:
            split[j] = 48
        window = (shock.start * 60, shock.end * 60) if shock.closure >= 0 else (0, 0)
        model = self.move(system.dark, split, shock.closure, *window)
        total, locations, a, w = consequences(
            self.pop, model.occ, self.calls, system, model.stats, actions
        )
        return SimpleNamespace(
            actions=actions,
            cost=sum(COST[k] for k in actions),
            model=model,
            metrics={**total, **model.log},
            locations=locations,
            system=system,
            response=a,
            wait=w,
        )
