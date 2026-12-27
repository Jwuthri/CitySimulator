"""Boarding simulation over immutable, dated GTFS journey plans."""

from collections import defaultdict
from datetime import date, timedelta
from functools import lru_cache

import numpy as np

from .importer import clock

# Physical places including standing. Mode defaults are scenario assumptions.
DEFAULTS = {
    "bus": 80,
    "tram": 200,
    "metro": 600,
    "rer": 1800,
    "train": 1100,
    "shuttle": 150,
    "cable": 10,
    "funicular": 60,
}
# Published examples for RER A, metro 14, T2, T3a/b, T5 and bus 258.
# The feed doesn't determine the actual consist assigned to each run.
FLEET = {
    "IDFM:C01742": 2600,
    "IDFM:C01384": 932,
    "IDFM:C01390": 420,
    "IDFM:C01391": 300,
    "IDFM:C01679": 300,
    "IDFM:C01684": 125,
    "IDFM:C01248": 100,
}


def capacities(n, override):
    override = dict(override or {})
    unknown = set(override) - set(n.route_key)
    if unknown:
        raise ValueError(f"Unknown route capacity {sorted(unknown)}")
    if any(type(x) is not int or not 1 <= x <= 10**6 for x in override.values()):
        raise ValueError("Capacity must be a positive integer number of passengers")
    return np.array(
        [override.get(r["id"], FLEET.get(r["id"], DEFAULTS[r["mode"]])) for r in n.routes], dtype="i4"
    )


class Boarding:
    """One run with its own queues. The same Plans can feed multiple experiments."""

    def __init__(self, n, plans, overrides=None):
        if plans.meta["timetable"] != n.meta["sha256"]:
            raise ValueError("These plans belong to a different timetable")
        self.n = n
        self.plans = plans
        self.g = plans.graph
        self.weight = plans.meta["weight"]
        self.capacity = capacities(n, overrides)
        self.override = dict(overrides or {})
        self.trips = len(n._trips)
        # Rows in graph are chronological. Permute into trip and stop sequence
        # order for segment occupancy (including different service dates).
        self.order = np.lexsort((self.g[:, 7], self.g[:, 4]))
        self.rank = np.empty(len(self.g), dtype="i4")
        self.rank[self.order] = np.arange(len(self.g))
        self._simulate()

    def _simulate(self):
        g = self.g
        plans = self.plans
        weight = self.weight
        requests, legs, offsets = plans.requests, plans.legs, plans.offsets
        grace = plans.meta["grace"] * 60
        # A later departure must actually stop at the requested alighting
        # platform. Skip short turns, other branches, and restricted calls.
        key = g[:, 5].astype("i8") * len(self.n.stops) + g[:, 2]
        order = key.argsort(kind="stable")
        keys = key[order]
        directions = self.n._trips["direction"][g[:, 4] % self.trips]

        @lru_cache(maxsize=200000)
        def destination(board, stop):
            trip = g[board, 4]
            for j in range(self.rank[board], len(g)):
                k = self.order[j]
                if g[k, 4] != trip:
                    break
                if g[k, 3] == stop and not (g[k, 6] & 2):
                    return int(k)
            return -1

        @lru_cache(maxsize=100000)
        def following(row, stop, earliest, deadline):
            line = key[row]
            begin = int(np.searchsorted(keys, line))
            end = int(np.searchsorted(keys, line, side="right"))
            candidates = order[begin:end]
            idx = int(np.searchsorted(candidates, row, side="right"))
            for b in candidates[idx:]:
                if g[b, 0] > deadline:
                    break
                if g[b, 0] < earliest or directions[b] != directions[row] or g[b, 6] & 1:
                    continue
                end_row = destination(int(b), stop)
                if end_row >= 0:
                    return int(b), end_row
            return -1, -1

        queue = defaultdict(list)
        occupancy = np.zeros(len(g), dtype="i4")
        self.denials = np.zeros(len(g), dtype="i4")
        self.boarded = np.zeros(len(g), dtype="i4")
        self.arrival = plans.arrivals.copy()
        self.wait = np.zeros(len(requests), dtype="i4")
        self.missed = np.zeros(len(requests), dtype="i4")
        self.refused = np.zeros(len(requests), dtype="i4")
        self.rejections = defaultdict(list)
        # Per planned leg, store actual boarding arc, last arc and time ready.
        self.actual = np.full(legs.shape, -1, dtype="i4")
        for i in np.flatnonzero(plans.arrivals >= 0):
            rider = int(i)
            j = int(offsets[rider])
            b, e, access = legs[j]
            queue[int(b)].append((int(requests[rider, 4]) + int(access), rider, j, int(e)))
        for row in range(len(g)):
            candidates = queue.pop(row, None)
            if not candidates:
                continue
            # All passengers still on board have priority. Riders alighting
            # here only occupy the preceding arc. Break equal ready times by ID.
            begin = self.rank[row]
            cap = self.capacity[g[row, 5]]
            departure = int(g[row, 0])
            for ready, rider, j, end in sorted(candidates):
                if ready > departure:
                    raise RuntimeError("Passenger scheduled before platform arrival")
                if occupancy[begin] + weight > cap:
                    self.denials[row] += weight
                    self.refused[rider] += 1
                    self.rejections[j].append(row)
                    deadline = int(g[legs[j, 0], 0]) + grace
                    b, e = following(row, int(g[end, 3]), departure, deadline)
                    if b < 0:
                        self.arrival[rider] = -3
                        self.actual[j, 2] = ready
                        self.wait[rider] += departure - ready
                    else:
                        queue[b].append((ready, rider, j, e))
                    continue
                occupancy[begin : self.rank[end] + 1] += weight
                self.boarded[row] += weight
                self.actual[j] = (row, end, ready)
                self.wait[rider] += departure - ready
                arrival = int(g[end, 1])
                if j + 1 == offsets[rider + 1]:
                    egress = int(plans.arrivals[rider] - g[legs[j, 1], 1])
                    self.arrival[rider] = arrival + egress
                    continue
                j += 1
                b, e, walk = map(int, legs[j])
                ready = arrival + walk
                planned = int(g[b, 0])
                if ready > planned:
                    self.missed[rider] += 1
                    b, e = following(b, int(g[e, 3]), ready, planned + grace)
                if b < 0:
                    self.arrival[rider] = -3
                    self.actual[j, 2] = ready
                else:
                    queue[b].append((ready, rider, j, e))
        if queue:
            raise RuntimeError("A transfer was scheduled in the past")
        self.load = occupancy[self.rank]
        if np.any(self.load > self.capacity[g[:, 5]]):
            raise RuntimeError("Passenger capacity invariant violated")

    def service(self, row):
        day, trip = divmod(int(self.g[row, 4]), self.trips)
        info = self.n._trip(trip)
        return dict(
            info,
            service=(date.fromisoformat(self.plans.meta["day"]) + timedelta(days=day)).isoformat(),
            departure=clock(self.g[row, 0]),
        )

    def vehicle(self, trip, service):
        """Boarding and alighting on a specific dated run within the planning interval."""
        key = self.n.db.execute("SELECT i FROM trips WHERE id=?", (trip,)).fetchone()
        if key is None:
            raise ValueError("Unknown trip")
        offset = (date.fromisoformat(service) - date.fromisoformat(self.plans.meta["day"])).days
        rows = np.flatnonzero(self.g[:, 4] == key[0] + offset * self.trips)
        if len(rows) == 0:
            raise ValueError("Trip outside the simulation window")
        events = []
        previous = 0
        for i in rows:
            current = int(self.load[i])
            st = self.n.stops[self.g[i, 2]]
            boarded = int(self.boarded[i])
            events.append(
                {
                    "stop": st["id"],
                    "name": st["name"],
                    "departure": clock(self.g[i, 0]),
                    "load": current,
                    "boarded": boarded,
                    "alighted": previous + boarded - current,
                    "denied": int(self.denials[i]),
                }
            )
            previous = current
        last = self.n.stops[self.g[rows[-1], 3]]
        return {
            "trip": trip,
            "service": service,
            "capacity": int(self.capacity[self.g[rows[0], 5]]),
            "calls": events,
            "end": last["name"],
            "arrival": clock(self.g[rows[-1], 1]),
        }

    def passenger(self, i):
        p = self.plans
        if not 0 <= i < len(self.arrival):
            raise ValueError("Unknown passenger")
        home, work, a, b, at = map(int, p.requests[i])
        arrival = int(self.arrival[i])
        planned = int(p.arrivals[i])
        status = {-1: "no_itinerary", -2: "no_access", -3: "stranded"}.get(arrival, "arrived")
        legs = []
        for j in range(p.offsets[i], p.offsets[i + 1]):
            u, v, walk = map(int, p.legs[j])
            x, y, t = map(int, self.actual[j])
            leg = {
                "origin": self.n.stops[self.g[u, 2]],
                "destination": self.n.stops[self.g[v, 3]],
                "walk_seconds": walk,
                "ready": clock(t) if t >= 0 else None,
                "planned": dict(self.service(u), arrival=clock(self.g[v, 1])),
                "missed": bool(t > self.g[u, 0]),
                "denied": [self.service(r) for r in self.rejections.get(j, ())],
                "actual": None,
            }
            if x >= 0:
                leg["actual"] = dict(
                    self.service(x),
                    arrival=clock(self.g[y, 1]),
                    wait_seconds=int(self.g[x, 0] - t),
                    passengers=int(self.load[x]),
                    capacity=int(self.capacity[self.g[x, 5]]),
                )
            legs.append(leg)
        return {
            "id": int(i),
            "weight": self.weight,
            "home": home,
            "work": work,
            "origin": p.points[a].tolist(),
            "destination": p.points[b].tolist(),
            "request": clock(at),
            "status": status,
            "scheduled": clock(planned) if planned >= 0 else None,
            "arrival": clock(arrival) if arrival >= 0 else None,
            "delay_seconds": arrival - planned if arrival >= 0 else None,
            "wait_seconds": int(self.wait[i]) if planned >= 0 else None,
            "legs": legs,
        }

    def summary(self):
        w = self.weight
        arrived = self.arrival >= 0

        def count(mask):
            return int(np.count_nonzero(mask)) * w

        def describe(a):
            if not len(a):
                return None
            return {
                "mean": round(float(a.mean()), 2),
                "p50": float(np.median(a)),
                "p95": float(np.percentile(a, 95)),
                "max": int(a.max()),
            }

        delayed = self.arrival > self.plans.arrivals
        delay = self.arrival[delayed] - self.plans.arrivals[delayed]
        return {
            "representatives": len(arrived),
            "passengers": w * len(arrived),
            "no_access": count(self.arrival == -2),
            "no_itinerary": count(self.arrival == -1),
            "arrived": count(arrived),
            "stranded": count(self.arrival == -3),
            "passengers_denied": count(self.refused),
            "denied_boardings": int(self.denials.sum()),
            "passengers_missed": count(self.missed),
            "missed_connections": int(self.missed.sum()) * w,
            "delayed": count(delayed),
            "delay_seconds_among_delayed": describe(delay),
            "total_delay_passenger_hours": round(float(delay.sum()) * w / 3600.0, 2),
            "wait_seconds_among_arrivals": describe(self.wait[arrived]),
            "boardings": int(self.boarded.sum()),
        }

    def report(self):
        """Small web summary. Raw outcomes and per-segment data stay available separately."""
        p = self.plans
        g = self.g
        w = self.weight
        routes = g[:, 5]
        sizes = len(self.n.routes)
        totals = np.bincount(routes, weights=self.boarded, minlength=sizes)
        denials = np.bincount(routes, weights=self.denials, minlength=sizes)
        peaks = np.zeros(sizes, dtype="i4")
        np.maximum.at(peaks, routes, self.load)
        crowded = (self.load >= self.capacity[routes] * 0.9) & (self.load > 0)
        busy = np.bincount(routes[crowded], minlength=sizes)
        by_route = []
        for i in np.argsort(-denials, kind="stable"):
            if not (totals[i] or denials[i]):
                continue
            r = self.n.routes[i]
            by_route.append(
                {
                    "route": r["id"],
                    "name": r["name"],
                    "mode": r["mode"],
                    "peak": int(peaks[i]),
                    "capacity": int(self.capacity[i]),
                    "crowded_segments": int(busy[i]),
                    "boardings": int(totals[i]),
                    "denied": int(denials[i]),
                }
            )
        # Report failure events by boarding platform. Repeated attempts are
        # counted each time, separately from unique passengers in summary().
        stops = {}
        for i in np.flatnonzero(self.denials):
            src = int(g[i, 2])
            s = self.n.stops[src]
            row = stops.setdefault(
                src,
                {
                    "id": s["id"],
                    "name": s["name"],
                    "lat": s["lat"],
                    "lon": s["lon"],
                    "denied": 0,
                    "worst": 0,
                },
            )
            row["denied"] += int(self.denials[i])
            if self.denials[i] > row["worst"]:
                row.update(
                    worst=int(self.denials[i]),
                    line=self.service(i),
                    load=int(self.load[i]),
                    capacity=int(self.capacity[g[i, 5]]),
                )
        examples = []
        for j, rows in self.rejections.items():
            i = int(np.searchsorted(p.offsets, j, side="right") - 1)
            if (
                self.arrival[i] >= 0
                and self.missed[i]
                and self.n.routes[g[rows[0], 5]]["mode"] in ("train", "rer")
            ):
                examples.append(self.passenger(i))
                break
        for mask in [
            (self.missed > 0) & (self.arrival >= 0),
            (self.refused > 0) & (self.missed == 0) & (self.arrival >= 0),
            self.arrival == -3,
            self.arrival >= 0,
        ]:
            ids = np.flatnonzero(mask)
            if len(ids):
                examples.append(self.passenger(int(ids[0])))
        return {
            "meta": p.meta,
            "overrides": self.override,
            "summary": self.summary(),
            "routes": by_route,
            "platforms": sorted(stops.values(), key=lambda s: -s["denied"]),
            "examples": examples,
            "hours": [
                {
                    "hour": i,
                    "requested": int(np.count_nonzero(p.requests[:, 4] // 3600 == i)) * w,
                    "denied": int(self.denials[g[:, 0] // 3600 == i].sum()),
                }
                for i in range(p.meta["start"] // 3600, p.meta["end"] // 3600 + 1)
            ],
        }

    def save(self, folder):
        """Save compact arrays for analysis and a JSON report for the viewer."""
        import json
        from pathlib import Path

        folder = Path(folder)
        report = json.dumps(self.report(), ensure_ascii=False, allow_nan=False)
        folder.mkdir(parents=True, exist_ok=False)
        np.savez_compressed(
            folder / "results.npz",
            arrival=self.arrival,
            wait=self.wait,
            refused=self.refused,
            missed=self.missed,
            load=self.load,
            boarded=self.boarded,
            denials=self.denials,
            actual=self.actual,
            capacity=self.capacity,
            rejected=np.array(
                [(j, r) for j, rows in self.rejections.items() for r in rows], dtype="i4"
            ).reshape(-1, 2),
        )
        (folder / "report.json").write_text(report)

    @classmethod
    def load(cls, n, plans, folder):
        import json
        from pathlib import Path

        folder = Path(folder)
        report = json.loads((folder / "report.json").read_text())
        if report["meta"] != plans.meta:
            raise ValueError("Experiment and demand plan do not match")
        self = cls.__new__(cls)
        self.n, self.plans, self.g = n, plans, plans.graph
        self.trips = len(n._trips)
        self.weight = plans.meta["weight"]
        self.override = report["overrides"]
        self.rejections = defaultdict(list)
        with np.load(folder / "results.npz", allow_pickle=False) as z:
            for name in (
                "arrival",
                "wait",
                "refused",
                "missed",
                "load",
                "boarded",
                "denials",
                "actual",
                "capacity",
            ):
                setattr(self, name, z[name])
            for j, r in z["rejected"]:
                self.rejections[int(j)].append(int(r))
        return self
