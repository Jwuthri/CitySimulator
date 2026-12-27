"""Read-only IDFM time graph. Native GTFS identifiers never depend on Unity tile IDs."""

import itertools
import json
import math
import sqlite3
import statistics
import struct
import unicodedata
from collections import defaultdict
from datetime import date, timedelta
from functools import lru_cache
from pathlib import Path

import numpy as np

from .importer import HOME, clock, seconds

DAY = 86400


def fold(name):
    return "".join(c for c in unicodedata.normalize("NFKD", name).casefold() if c.isalnum())


def _window(start, end):
    a, b = seconds(start), seconds(end)
    if a >= b:
        raise ValueError("Supply an increasing window. Use 25:00 for 01:00 next day.")
    return a, b


class TransitNetwork:
    def __init__(self, path=HOME / "network"):
        self.path = Path(path).resolve()
        self.meta = json.loads((self.path / "manifest.json").read_text())
        if self.meta["version"] != 1:
            raise ValueError("Recompile the transit feed")
        self.calendar = json.loads((self.path / "calendar.json").read_text())
        self.db = sqlite3.connect(
            (self.path / "network.sqlite").as_uri() + "?mode=ro&immutable=1",
            uri=True,
            check_same_thread=False,
        )
        self.db.row_factory = sqlite3.Row
        self.routes = [dict(r) for r in self.db.execute("SELECT * FROM routes ORDER BY i")]
        self.stops = [dict(r) for r in self.db.execute("SELECT * FROM stops ORDER BY i")]
        self.route_key = {r["id"]: r["i"] for r in self.routes}
        self.stop_key = {s["id"]: s["i"] for s in self.stops}
        self.children = defaultdict(list)
        self.names = defaultdict(list)
        self.stations = defaultdict(list)
        for s in self.stops:
            if s["type"] == 0:
                self.children[s["parent"] or s["id"]].append(s["i"])
                self.names[fold(s["name"])].append(s["i"])
            elif s["type"] == 1:
                self.stations[fold(s["name"])].append(s["id"])
        self._positions = np.array([(s["lat"], s["lon"]) for s in self.stops])
        self._boarding = np.array([s["type"] == 0 for s in self.stops])
        self.links = defaultdict(list)
        self.self_transfer = {}
        for a, b, kind, minimum in self.db.execute("SELECT * FROM transfers"):
            if a == b:
                self.self_transfer[a] = minimum if kind != 3 else 10**9
            elif kind != 3:
                self.links[a].append((b, minimum))
        for key in ("trips", "calls", "offsets", "departures", "platforms"):
            setattr(
                self, "_" + key, np.load(self.path / (key + ".npy"), mmap_mode="r", allow_pickle=False)
            )
        self.bounds = np.searchsorted(
            self._calls["stop"][self._platforms], np.arange(len(self.stops) + 1)
        )
        self.invalid = np.zeros(len(self._trips), dtype=bool)
        if self.meta["invalid_trips"]:
            self.invalid[np.load(self.path / "invalid.npy")] = True
        # Cache per instance rather than keeping feeds alive globally.
        self._active = lru_cache(8)(self._active)
        self._graph = lru_cache(2)(self._graph)
        self._trip = lru_cache(16384)(self._trip)

    def close(self):
        self.db.close()
        for method in (self._graph, self._active, self._trip):
            method.cache_clear()

    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.close()

    def search(self, name, limit=30):
        q = fold(name)
        if not q:
            return []
        rows = [s for s in self.stops if s["type"] == 1 and q in fold(s["name"])]
        rows.sort(key=lambda s: (fold(s["name"]) != q, len(s["name"]), s["id"]))
        return rows[:limit]

    def platform_ids(self, stop):
        """Resolve an ID or unambiguous name. Return local boarding keys."""
        if stop in self.stop_key:
            s = self.stops[self.stop_key[stop]]
            if s["type"] == 0:
                return [s["i"]]
            result = self.children.get(stop)
        else:
            q = fold(stop)
            parents = set(self.stations.get(q, ()))
            for i in self.names.get(q, ()):
                point = self.stops[i]
                parents.add(point["parent"] or point["id"])
            if len(parents) > 1:
                raise ValueError("Ambiguous stop name. Choose a station ID from the search results.")
            result = self.children.get(next(iter(parents), None))
        if not result:
            raise ValueError(f"No boarding platforms for {stop!r}")
        return result

    def nearby(self, lat, lon, radius=600):
        """Access costs to each platform in seconds, straight line at 1.25 m/s."""
        if not (-90 <= lat <= 90 and -180 <= lon <= 180 and 0 < radius <= 3000):
            raise ValueError("Invalid coordinates or walking radius")
        dy = (self._positions[:, 0] - lat) * 111320
        dx = (self._positions[:, 1] - lon) * (111320 * math.cos(math.radians(lat)))
        d = np.sqrt(dx * dx + dy * dy)
        return {int(i): math.ceil(d[i] / 1.25) for i in np.flatnonzero((d <= radius) & self._boarding)}

    def connections(self, stop):
        return [
            {"origin": self.stops[src]["id"], "destination": self.stops[dst], "min_seconds": t}
            for src in self.platform_ids(stop)
            for dst, t in self.links[src]
        ]

    def _date(self, day):
        d = date.fromisoformat(day)
        if not self.meta["start"] <= d.isoformat() <= self.meta["end"]:
            raise ValueError(f"Outside published calendar {self.meta['start']} to {self.meta['end']}")
        return d

    def _active(self, day):
        services = np.array([day in dates for dates in self.calendar.values()], dtype=bool)
        return services[self._trips["service"]] & ~self.invalid

    def _trip(self, index):
        row = self.db.execute("SELECT * FROM trips WHERE i=?", (int(index),)).fetchone()
        t = self._trips[index]
        r = self.routes[t["route"]]
        return {
            "trip": row["id"],
            "headsign": row["headsign"],
            "shape": row["shape"],
            "route": r["id"],
            "mode": r["mode"],
            "line": r["name"],
            "direction": int(t["direction"]),
        }

    def trip(self, trip_id, geometry=False):
        row = self.db.execute("SELECT i FROM trips WHERE id=?", (trip_id,)).fetchone()
        if not row:
            raise ValueError("Unknown trip")
        i = row[0]
        a, b = self._offsets[i : i + 2]
        result = dict(
            self._trip(i),
            calls=[
                {
                    "sequence": int(r["seq"]),
                    "stop": self.stops[r["stop"]]["id"],
                    "name": self.stops[r["stop"]]["name"],
                    "arrival": clock(r["arr"]),
                    "departure": clock(r["dep"]),
                    "pickup": int(r["pickup"]),
                    "dropoff": int(r["dropoff"]),
                }
                for r in self._calls[a:b]
            ],
        )
        if geometry:
            shape = self.db.execute(
                "SELECT points FROM shapes WHERE id=?", (result["shape"],)
            ).fetchone()
            result["points"] = json.loads(shape[0]) if shape else []
        return result

    def windows(self, stop, day):
        day = self._date(day).isoformat()
        return [
            dict(
                self._trip(r["trip"]),
                stop=self.stops[p]["id"],
                start=r["start"],
                end=r["end"],
                pickup=r["pickup"],
                dropoff=r["dropoff"],
            )
            for p in self.platform_ids(stop)
            for r in self.db.execute("SELECT * FROM windows WHERE stop=?", (p,))
            if self._active(day)[r["trip"]]
        ]

    def _days(self, day, a, b):
        for diff in range((a - self.meta["latest_departure"] + DAY - 1) // DAY, (b - 1) // DAY + 1):
            d = (day + timedelta(days=diff)).isoformat()
            if self.meta["start"] <= d <= self.meta["end"]:
                yield d, diff * DAY

    def departures(self, stop, day, start="00:00", end="24:00", route=None, direction=None):
        date0 = self._date(day)
        a, b = _window(start, end)
        lines = self._trips["route"]
        key = self.route_key[route] if route else None
        results = []
        for p in self.platform_ids(stop):
            rows = self._calls[self._platforms[self.bounds[p] : self.bounds[p + 1]]]
            rows = rows[rows["pickup"] == 0]
            if key is not None:
                rows = rows[lines[rows["trip"]] == key]
            if direction is not None:
                rows = rows[self._trips["direction"][rows["trip"]] == direction]
            for service, shift in self._days(date0, a, b):
                dep = rows["dep"] + shift
                mask = (dep >= a) & (dep < b) & self._active(service)[rows["trip"]]
                for r in rows[mask]:
                    results.append(
                        dict(
                            self._trip(int(r["trip"])),
                            stop=self.stops[p]["id"],
                            service=service,
                            time=clock(int(r["dep"]) + shift),
                        )
                    )
        return sorted(results, key=lambda r: (r["time"], r["trip"], r["stop"]))

    def headways(self, stop, day, start, end, route=None):
        """Intervals between actual scheduled departures, grouped by platform, line and direction."""
        groups = defaultdict(list)
        for r in self.departures(stop, day, start, end, route):
            groups[r["stop"], r["route"], r["direction"]].append(r)
        result = []
        for (platform, line, direction), rows in groups.items():
            times = [seconds(r["time"]) for r in rows]
            gaps = [b - a for a, b in itertools.pairwise(times)]
            result.append(
                {
                    "stop": platform,
                    "route": line,
                    "line": rows[0]["line"],
                    "mode": rows[0]["mode"],
                    "direction": direction,
                    "count": len(rows),
                    "first": rows[0]["time"],
                    "last": rows[-1]["time"],
                    "intervals_seconds": gaps,
                    "median_seconds": statistics.median(gaps) if gaps else None,
                }
            )
        return result

    def _graph(self, service):
        """Sorted connections for one service day. One record per consecutive pair of calls."""
        active = self._active(service)
        calls = self._calls
        order = self._departures
        # Build in chunks so full-network imports never need a second copy of the entire feed.
        blocks = []
        for offset in range(0, len(order), 500000):
            i = order[offset : offset + 500000]
            i = i[active[calls["trip"][i]]]
            i = i[i + 1 < len(calls)]
            i = i[calls["trip"][i] == calls["trip"][i + 1]]
            if not len(i):
                continue
            a, b = calls[i], calls[i + 1]
            block = np.empty((len(i), 8), dtype="<i4")
            block[:, 0] = a["dep"]
            block[:, 1] = b["arr"]
            block[:, 2] = a["stop"]
            block[:, 3] = b["stop"]
            block[:, 4] = a["trip"]
            block[:, 5] = self._trips["route"][a["trip"]]
            block[:, 6] = (a["pickup"] != 0).astype("i4") + 2 * (b["dropoff"] != 0)
            block[:, 7] = i
            blocks.append(block)
        return np.concatenate(blocks) if blocks else np.empty((0, 8), dtype="<i4")

    def interval(self, day, start, end):
        """Return dated connections sorted by departure seconds relative to day."""
        parts = []
        for d, delta in self._days(day, start, end):
            graph = self._graph(d)
            lo, hi = np.searchsorted(graph[:, 0], [start - delta, end - delta])
            block = graph[lo:hi]
            if not len(block):
                continue
            if delta:
                block = block.copy()
                block[:, :2] += delta
                # A run after midnight and the same trip ID on the next service day are distinct.
                block[:, 4] += delta // DAY * len(self._trips)
            parts.append(block)
        if not parts:
            return np.empty((0, 8), dtype="<i4")
        if len(parts) > 1:
            data = np.concatenate(parts)
            data = data[np.argsort(data[:, 0], kind="stable")]
        else:
            data = parts[0]
        return data

    def _connections(self, day, start, end):
        yield from struct.iter_unpack("<8i", self.interval(day, start, end))

    def journey(
        self,
        origin,
        destination,
        day,
        at,
        *,
        closed_routes=(),
        modes=(),
        horizon=180,
        same_platform=120,
        radius=600,
    ):
        """Earliest arrival by published stop calls and platform transfer links.

        Origin and destination station IDs include their child platforms. No arbitrary
        inter-station teleporting. A journey must finish within horizon minutes.
        """
        date0 = self._date(day)
        start = seconds(at)
        if not 1 <= horizon <= 720 or start >= DAY:
            raise ValueError("Use a local departure before midnight and a horizon of 1..720 minutes")
        end = start + horizon * 60
        blocked = {self.route_key[k] for k in closed_routes}
        if modes:
            if not set(modes).issubset(self.meta["by_mode"]):
                raise ValueError("Unknown mode")
            blocked.update(r["i"] for r in self.routes if r["mode"] not in modes)
        if not 0 <= same_platform <= 3600:
            raise ValueError("Invalid platform change time")

        def endpoints(key):
            if isinstance(key, (tuple, list)):
                return self.nearby(*key, radius=radius)
            return {i: 0 for i in self.platform_ids(key)}

        origins = endpoints(origin)
        goals = endpoints(destination)
        if not origins or not goals:
            return None
        if (
            not isinstance(origin, (tuple, list))
            and not isinstance(destination, (tuple, list))
            and goals.keys() & origins.keys()
        ):
            return {
                "arrival": clock(start),
                "departure": clock(start),
                "seconds": 0,
                "transfers": 0,
                "legs": [],
            }
        ready = [end + 1] * len(self.stops)
        arrived = [end + 1] * len(self.stops)
        paths = [None] * len(self.stops)
        for p, walk in origins.items():
            ready[p] = start + walk
        best = end + 1
        final = None
        onboard = {}
        # Ordered scan preserves the same trip through intermediate stops where pickup
        # or alighting is prohibited. Walk times are lower bounds on connections.
        for dep, arr, src, dst, trip, route, restrictions, call in self._connections(date0, start, end):
            if dep >= best:
                break
            if route in blocked:
                continue
            if trip not in onboard:
                if restrictions & 1 or ready[src] > dep:
                    continue
                onboard[trip] = (paths[src], src, dep, ready[src], call)
            if restrictions & 2 or arr >= arrived[dst] or arr >= best:
                continue
            arrived[dst] = arr
            parent, entry, board, earliest, boarding_call = onboard[trip]
            path = (parent, trip, entry, dst, board, arr, earliest, boarding_call, call + 1)
            if dst in goals and arr + goals[dst] < best:
                final, best = path, arr + goals[dst]
            change = arr + self.self_transfer.get(dst, same_platform)
            if change < ready[dst]:
                ready[dst], paths[dst] = change, path
            for p, walk in self.links.get(dst, ()):
                if arr + walk < ready[p]:
                    ready[p], paths[p] = arr + walk, path
        if final is None:
            return None
        access_end = goals[final[3]]
        legs = []
        while final:
            parent, number, src, dst, dep, arr, earliest, first, last = final
            delta, trip = divmod(number, len(self._trips))
            legs.append(
                dict(
                    self._trip(trip),
                    origin=self.stops[src],
                    destination=self.stops[dst],
                    board_sequence=int(self._calls[first]["seq"]),
                    alight_sequence=int(self._calls[last]["seq"]),
                    service=(date0 + timedelta(days=delta)).isoformat(),
                    departure=clock(dep),
                    arrival=clock(arr),
                    transfer_seconds=earliest - parent[5] if parent else 0,
                    wait_seconds=dep - earliest,
                )
            )
            final = parent
        legs.reverse()
        return {
            "departure": clock(start),
            "arrival": clock(best),
            "seconds": best - start,
            "access_seconds": origins[legs[0]["origin"]["i"]],
            "egress_seconds": access_end,
            "transfers": len(legs) - 1,
            "legs": legs,
        }

    def line(self, route, day, direction=0):
        """All stops and paths of the scheduled variants, plus a representative trip for display."""
        day = self._date(day).isoformat()
        key = self.route_key[route]
        ids = np.flatnonzero(
            self._active(day) & (self._trips["route"] == key) & (self._trips["direction"] == direction)
        )
        scheduled = ids[self._offsets[ids + 1] > self._offsets[ids]]
        result = dict(self.routes[key], trips=len(scheduled), direction=direction, stops=[], shapes=[])
        if not len(scheduled):
            return result
        start = self._offsets[scheduled]
        ends = self._offsets[scheduled + 1]
        first = self._calls["dep"][start]
        longest = np.argmax(ends - start)
        result.update(
            first=clock(first.min()),
            last=clock(first.max()),
            example=self._trip(scheduled[longest])["trip"],
        )
        seen = {}
        shapes = set()
        for j in [longest, *range(len(scheduled))]:
            rows = self._calls[start[j] : ends[j]]
            for i in rows["stop"]:
                seen.setdefault(int(i), None)
            shape = self._trip(scheduled[j])["shape"]
            if shape not in shapes:
                shapes.add(shape)
                geom = self.db.execute("SELECT points FROM shapes WHERE id=?", (shape,)).fetchone()
                if geom:
                    result["shapes"].append(json.loads(geom[0]))
                elif not shape:
                    result["shapes"].append(
                        [[self.stops[i]["lat"], self.stops[i]["lon"]] for i in rows["stop"]]
                    )
        result["stops"] = [self.stops[i] for i in seen]
        return result
