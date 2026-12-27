"""Bounded, read-only JSON queries on one street experiment."""

import json

import numpy as np

from ..gtfs.census import project
from .importer import CONTROLS, KINDS
from .queues import BINS
from .routing import roads
from .traffic import read


def screen(latlon):
    return np.rint(project(np.array(latlon) - [48.8566, 2.3522])[:, ::-1] * [1, -1]).astype("i4")


class TrafficView:
    def __init__(self, n, folder):
        self.n = n
        self.folder = folder
        info = self.info()
        if info["network"] != json.loads((folder / "roads.json").read_text()):
            raise ValueError("Street map changed. Run a new comparison.")
        if info["paths"] != json.loads((folder / "paths.json").read_text()):
            raise ValueError("Street routes changed. Run a new comparison.")
        self.names = json.loads((folder / "names.json").read_text())
        self.r = r = roads(folder)
        self.pos = screen(r.pos)
        self.xy = screen(r.xy)
        self.x = read(folder / "impact/links.npz")
        a, b = self.pos[r.src], self.pos[r.dst]
        self.left, self.top = np.minimum(a, b).T.copy()
        self.right, self.bottom = np.maximum(a, b).T.copy()
        self.buses = None
        self.lag = None
        self.driving = None
        self.hot = np.max(self.x.test - self.x.base, axis=1)
        self.peak = np.argmax(self.x.test - self.x.base, axis=1)
        self.rank = np.argsort(-self.hot)
        from scipy.spatial import cKDTree

        zones = json.loads((folder.parent / "demand/zones.json").read_text())
        self.zones = sorted(zones.values(), key=lambda z: -z["resident_workers"])
        self.centers = screen([z["center"] for z in self.zones])
        self.tree = cKDTree(self.centers)

    def info(self):
        report = json.loads((self.folder / "impact/report.json").read_text())
        if report["timetable"] != self.n.meta["sha256"]:
            raise ValueError("Street experiment uses a different schedule")
        return report

    def name(self, e):
        return self.names[self.r.label[e]] or KINDS[self.r.kind[e]].replace("_", " ").title()

    def path(self, e):
        a, b = self.r.begin[e], self.r.end[e]
        if a > b:
            return self.xy[b : a + 1][::-1]
        return self.xy[a : b + 1]

    def overview(self):
        data = self.info()
        data["hot"] = self.search("")
        data["towns"] = [[z["name"], *p] for z, p in zip(self.zones, self.centers.tolist())]
        rivers = self.folder / "rivers.json"
        data["water"] = (
            [screen(x).ravel().tolist() for x in json.loads(rivers.read_text())]
            if rivers.exists()
            else []
        )
        return data

    def town(self, e):
        _, i = self.tree.query(self.pos[self.r.dst[e]])
        return self.zones[i]["name"]

    def search(self, part):
        rows = []
        used = set()
        if part:
            match = np.asarray([part.casefold() in s.casefold() for s in self.names])
            order = self.rank[match[self.r.label[self.rank]]]
        else:
            order = self.rank
        for e in order:
            name = self.name(e)
            town = self.town(e)
            if (name, town) in used:
                continue
            used.add((name, town))
            rows.append([int(e), name, town, round(float(self.hot[e]), 1), int(self.peak[e])])
            if len(rows) >= 30:
                break
        return rows

    def street(self, e):
        r = self.r
        if not 0 <= e < len(r.src):
            raise ValueError("Unknown directed road")
        via = self.pos[r.dst[e]]
        connections = np.flatnonzero(r.src == r.dst[e])
        reverse = connections[r.dst[connections] == r.src[e]]
        return dict(
            name=self.name(e),
            kind=KINDS[r.kind[e]],
            town=self.town(e),
            shape=self.path(e).ravel().tolist(),
            way=int(r.way[e]),
            length=round(float(r.metres[e])),
            lanes=int(r.lanes[e]),
            mapped=bool(r.mapped[e]),
            continued=bool(r.continued[e]),
            reserved=int(r.bus[e]),
            speed=int(r.speed[e]),
            limit=bool(r.limit[e]),
            control=CONTROLS[r.control[e]],
            ends=via.tolist(),
            reverse=int(reverse[0]) if len(reverse) else None,
            latlon=r.pos[r.dst[e]].tolist(),
            capacity=int(r.rate[e] * (0.5 if r.control[e] == 1 else 1)),
            outgoing=len(connections),
            **{key: np.round(value[e].astype(float), 2).tolist() for key, value in vars(self.x).items()},
        )

    def tile(self, q):
        x, y, w, h, slot = (int(q[k]) for k in ("x", "y", "w", "h", "slot"))
        if not 0 <= slot < BINS or max(abs(x), abs(y), w, h) > 500000 or min(w, h) < 1:
            raise ValueError("Invalid viewport or time")
        keep = (self.left < x + w) & (self.right > x) & (self.top < y + h) & (self.bottom > y)
        edges = np.flatnonzero(keep)
        r = self.r
        if len(edges) > 20000:
            # Always retain hotspots. At large scales keep busiest major links.
            score = (
                (15 - r.kind[edges].astype(float)) * 150
                + self.x.new[edges, slot]
                + np.minimum(30.0, self.hot[edges]) * 300.0
            )
            edges = edges[np.argpartition(-score, 19999)[:20000]]
        rows = []
        for e in edges.tolist():
            rows.append(
                [
                    e,
                    int(r.kind[e]),
                    int(r.control[e]),
                    int(r.bus[e]),
                    int(self.x.new[e, slot]),
                    round(float(self.x.base[e, slot]), 2),
                    round(float(self.x.test[e, slot]), 2),
                    *self.path(e).ravel().tolist(),
                ]
            )
        return rows

    def bus(self, plans, route):
        i = next(r["i"] for r in self.n.routes if r["id"] == route and r["mode"] == "bus")
        if self.buses is None:
            self.buses = read(self.folder / "buses.npz")
        if self.lag is None:
            with np.load(self.folder / "impact/people.npz") as z:
                self.lag = z["lag"]
        g = plans.graph
        rows = np.flatnonzero(g[:, 5] == i)
        if not len(rows):
            raise ValueError("Route not active")
        order = rows[np.lexsort((g[rows, 7], g[rows, 4]))]
        end = order[np.r_[np.diff(g[order, 4]) != 0, True]]
        chosen = end[np.argmax(self.lag[end])]
        group = order[g[order, 4] == g[chosen, 4]]
        result = []
        b = self.buses
        for row in group:
            k = b.key[row]
            edges = b.path[b.ptr[k] : b.ptr[k + 1]] if k >= 0 else []
            points = np.concatenate([self.path(e) for e in edges]).ravel().tolist() if len(edges) else []
            result.append([self.n.stops[g[row, 3]]["name"], int(g[row, 1]), int(self.lag[row]), points])
        return {
            "origin": self.n.stops[g[group[0], 2]]["name"],
            "depart": int(g[group[0], 0]),
            "stops": result,
        }

    def query(self, path, q, plans):
        if path == "/traffic-data":
            return self.overview()
        if path == "/traffic-map":
            return self.tile(q)
        if path == "/traffic-road":
            return self.street(int(q["id"]))
        if path == "/traffic-search":
            return self.search(q["q"])
        if path == "/traffic-person":
            return self.person(plans(), int(q["id"]) if "id" in q else None)
        if path == "/traffic-bus":
            try:
                return self.bus(plans(), q["id"])
            except StopIteration:
                raise ValueError("Unknown bus line") from None
        raise ValueError("Unknown traffic query")

    def commute_path(self, plans, who, legs, driving):
        """Only show assigned street paths. Avoid straight-line substitutes."""
        parts = []
        if driving:
            if self.driving is None:
                self.driving = read(self.folder / "driving.npz")
            d = self.driving
            i = d.row[len(d.depart) + who]
            edges = d.path[d.ptr[i] : d.ptr[i + 1]]
            if len(edges):
                parts.append(np.concatenate([self.path(e) for e in edges]).ravel().tolist())
        if len(legs):
            g = plans.graph
            if self.buses is None:
                self.buses = read(self.folder / "buses.npz")
            b = self.buses
            for enter, exit_row, _ in legs:
                if self.n.routes[g[enter, 5]]["mode"] != "bus":
                    continue
                rows = np.flatnonzero(g[:, 4] == g[enter, 4])
                for row in rows:
                    if g[enter, 7] <= g[row, 7] <= g[exit_row, 7] and b.key[row] >= 0:
                        k = b.key[row]
                        edges = b.path[b.ptr[k] : b.ptr[k + 1]]
                        parts.append(np.concatenate([self.path(e) for e in edges]).ravel().tolist())
        return parts

    def person(self, plans, who):
        """Observe both saved branches without advancing either simulation."""
        from ..gtfs.choices import CAR, MODES, OPTIONS

        info = self.info()
        root = self.folder / "impact"
        if not info["days"] or not (root / "feedback/state.npz").exists():
            raise ValueError("Complete the feedback experiment first.")
        if plans.meta["plan_hash"] != info["paths"]["plan"]:
            raise ValueError("Commute plans changed.")
        with np.load(root / "people.npz") as paired:
            if who is None:
                # A reproducible example who missed a transfer on the paired
                # morning and made a different subsequent decision.
                final = info["days"][-1]["feedback"]["day"]

                def choices(side):
                    return np.load(root / side / f"day-{final:04d}.npy", mmap_mode="r")["choice"]

                changed = choices("control") != choices("feedback")
                missed = paired["missed_after"] > paired["missed_before"]
                who = int(np.argmax(changed.astype(int) * 2 + missed))
            if not 0 <= who < len(plans.requests):
                raise ValueError("No commuter with that ID")
            result = {
                k: int(paired[k][who])
                for k in ("depart", "before", "after", "missed_before", "missed_after")
            }
        zones = json.loads((self.folder.parent / "demand/zones.json").read_text())
        home, work = plans.requests[who, :2]
        result.update(id=who, home=zones[str(home)]["name"], work=zones[str(work)]["name"])
        result["anchors"] = screen(plans.points[plans.requests[who, 2:4]]).tolist()
        result["paths"] = {}
        for side in ("control", "feedback"):
            entries = []
            with np.load(root / side / "state.npz") as z:
                depart, mode = z["depart"][who], z["mode"][who]
                first, last = z["first"][who], z["last"][who]
                legs = z["legs"]
                paths = []
                for a, b in zip(first, last):
                    lines = [self.n.routes[plans.graph[k, 5]] for k in legs[a:b, 0]]
                    paths.append([r["mode"] + " " + r["name"] for r in lines])
            for row in info["days"]:
                day = row[side]["day"]
                obs = np.load(root / side / f"day-{day:04d}.npy", mmap_mode="r")[who]
                k = int(obs["choice"])
                name = f"{side}-{k}"
                if name not in result["paths"]:
                    result["paths"][name] = self.commute_path(
                        plans, who, legs[first[k] : last[k]], k == CAR
                    )
                entries.append(
                    {
                        "day": day,
                        "trace": name,
                        "mode": MODES[mode[k]],
                        "choice": OPTIONS[k],
                        "depart": int(depart[k]),
                        "arrival": int(obs["arrival"]),
                        "wait": int(obs["wait"]),
                        "missed": int(obs["missed"]),
                        "path": paths[k],
                    }
                )
            result[side] = entries
        return result
