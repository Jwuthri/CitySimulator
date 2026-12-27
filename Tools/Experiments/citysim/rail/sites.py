"""Extract paired local rail patterns from published GTFS geometry."""

import gzip
import json
from collections import Counter, defaultdict
from dataclasses import dataclass

import numpy as np
from scipy.spatial import cKDTree
from shapely.geometry import LineString, Point, box, shape
from shapely.ops import substring

from ..gtfs.census import BOUNDARIES, DATA, project

SCALE = project([1, 1])
PARIS_BOX = box(*project([48.78, 2.19]), *project([48.94, 2.49]))
GAP = 550
ACCESS = 600
TRANSFER = 350


@dataclass
class Corridor:
    line: str
    route: str
    ends: tuple
    track: LineString
    # (graph row, directed line string) in each peak, same local calling pattern
    runs: list

    def crossings(self, peak, xy):
        point = Point(xy)
        pairs = []
        for track, rows in self.runs[peak]:
            if track.distance(point) > 100:
                continue
            at = track.project(point)
            if min(at, track.length - at) < GAP - 50:
                continue
            pairs.extend((row, at / track.length) for row in rows)
        return pairs


def paris():
    with gzip.open(DATA / BOUNDARIES) as src:
        features = json.load(src)["features"]
    return {
        x["properties"]["code"]: shape(x["geometry"])
        for x in features
        if x["properties"]["departement"] == "75"
    }


def networks(n, plans):
    labels = [
        r["name"] if r["mode"] in {"rer", "train"} and r["name"] != "TER" else ""
        for r in n.routes
    ]
    rails = np.array(labels) != ""
    shape_ids = {
        i: s
        for i, s in n.db.execute("SELECT i,shape FROM trips")
        if rails[n._trips[i]["route"]]
    }
    wanted = set(shape_ids.values())
    shapes = {
        s: LineString(project(json.loads(blob)))
        for s, blob in n.db.execute("SELECT id,points FROM shapes")
        if s in wanted
    }
    stops = project(n._positions)
    stations = set()
    groups = defaultdict(lambda: [defaultdict(list) for _ in plans])
    pieces = {}
    for peak, p in enumerate(plans):
        for row in np.flatnonzero(rails[p.graph[:, 5]]):
            _, _, a, b, trip, r, _, _ = p.graph[row]
            stations.update([a, b])
            left, right = n.stops[a]["name"], n.stops[b]["name"]
            if left == right:
                continue
            key = shape_ids[trip % len(n._trips)], a, b
            if key not in pieces:
                pieces[key] = None
                path = shapes.get(key[0])
                if path is None:
                    continue
                pa, pb = Point(stops[a]), Point(stops[b])
                start, end = path.project(pa), path.project(pb)
                if (
                    abs(start - end) < 2 * GAP
                    or max(path.distance(pa), path.distance(pb)) > 220
                ):
                    continue
                segment = substring(path, start, end)
                # Exclude trips with an implausible projection around a loop.
                if segment.length > 2.5 * pa.distance(pb) + 500:
                    continue
                pieces[key] = segment
            if pieces[key] is not None:
                groups[(r, *sorted([left, right]))][peak][key].append(int(row))
    result = []
    for (r, left, right), peaks in sorted(groups.items()):
        ways = Counter()
        runs = []
        for subset in peaks:
            ways.update({k: len(rows) for k, rows in subset.items()})
            runs.append([(pieces[k], rows) for k, rows in subset.items()])
        k = ways.most_common(1)[0][0]
        track = pieces[k]
        if not track.intersects(PARIS_BOX):
            continue
        name = ("RER " if n.routes[r]["mode"] == "rer" else "Transilien ") + labels[r]
        a, b = k[1:]
        result.append(
            Corridor(
                name,
                n.routes[r]["id"],
                (n.stops[a]["name"], n.stops[b]["name"]),
                track,
                runs,
            )
        )
    return result, cKDTree(stops[sorted(stations)])


class Atlas:
    def __init__(self, n, plans):
        self.n = n
        self.plans = plans
        self.bounds = paris()
        self.tracks, self.stations = networks(n, plans)
        self.points = project(plans[0].points)
        self.demand = sum(
            np.bincount(p.requests[:, 2:4].ravel(), minlength=len(self.points))
            * p.meta["weight"]
            for p in plans
        )
        self.stops = project(n._positions)
        self.tree = cKDTree(self.stops)
        self.modes = defaultdict(set)
        for p in plans:
            g = p.graph
            # Identify platforms that actually have service in the assignment windows.
            pairs = np.unique(g[:, 2].astype("i8") * len(n.routes) + g[:, 5])
            for k in pairs:
                stop, r = divmod(k, len(n.routes))
                self.modes[stop].add(n.routes[r]["mode"])
        self.boundary = self.bounds["75056"]

    def propose(self, track, at):
        """An actual coordinate on the alignment, never a hard-coded station list."""
        section = self.tracks[track]
        if not GAP <= at <= section.track.length - GAP:
            return
        xy = np.array(section.track.interpolate(at).coords[0])
        lat, lon = xy / SCALE
        pt = Point(lon, lat)
        if not self.boundary.contains(pt) or self.stations.query(xy)[0] < GAP:
            return
        service = []
        for peak, p in enumerate(self.plans):
            hits = section.crossings(peak, xy)
            if not hits:
                return
            rows = [k for k, _ in hits]
            g = p.graph[rows]
            count = sum(self.n.stops[i]["name"] == section.ends[0] for i in g[:, 2])
            if min(count, len(rows) - count) < 3 or len(set(g[:, 4])) != len(rows):
                return
            service.append([count, len(rows) - count])
        near = self.tree.query_ball_point(xy, TRANSFER)
        platforms = [i for i in near if self.modes.get(i)]
        hubs = [i for i in platforms if self.modes[i] & {"metro", "tram"}]
        _, nearest = self.tree.query(xy, k=80)
        label = next(
            (self.n.stops[i]["name"] for i in nearest if self.modes.get(i)),
            section.ends[0],
        )
        district = next(
            (k for k, v in self.bounds.items() if k != "75056" and v.covers(pt)),
            "75056",
        )
        nearby = int(
            self.demand[np.linalg.norm(self.points - xy, axis=1) <= ACCESS].sum()
        )
        return {
            "track": track,
            "at": round(at, 2),
            "lat": float(lat),
            "lon": float(lon),
            "line": section.line,
            "route": section.route,
            "ends": list(section.ends),
            "district": district,
            "name": label,
            "service": service,
            "nearby": nearby,
            "platforms": len(platforms),
            "hubs": sorted({self.n.stops[i]["name"] for i in hubs}),
        }

    def seeds(self, step=180):
        out = []
        for k, section in enumerate(self.tracks):
            length = section.track.length
            for at in np.arange(length / 2 % step, length, step):
                proposal = self.propose(k, at)
                if proposal:
                    out.append(proposal)
        return out
