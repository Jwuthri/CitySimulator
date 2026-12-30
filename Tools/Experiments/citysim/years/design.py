"""Define experiments from geography, timetable patterns and pre-period inputs only."""

import json
from collections import Counter, defaultdict

import numpy as np
from scipy.spatial import cKDTree

from ..activity.sources import coordinates, read_grid
from ..gtfs import TransitNetwork
from ..gtfs.census import project
from ..line11 import ROOT as SHARED
from . import RAW
from .network import change, scan


def projects(panel):
    groups = {
        "IDFM:" + r["id_line"]: r["id_groupoflines"]
        for r in json.loads((RAW / "lines").read_bytes())
    }
    multiplicity = Counter(groups.values())
    cases = []
    for y, key, a, b, edge in scan(panel):
        g = groups[key]
        cases.append(
            (
                y - 1,
                y,
                g,
                a,
                b,
                edge,
                "shared"
                if multiplicity[g] > 1
                else "renumbered"
                if a["line"] != b["line"]
                else "pattern",
            )
        )
    for label, group, before, end, n in [
        ("T6", "A02149", 2015, 2016, 2),
        ("T3b", "A01757", 2017, 2019, 8),
        ("T1", "A01191", 2018, 2019, 1),
    ]:
        (b,) = [r for r in panel[2023]["routes"].values() if r["line"] == label]
        a = {**b, "xy": b["xy"][:-n], "names": b["names"][:-n]}
        cases.append(
            (before, end, group, a, b, list(range(len(a["xy"]), len(b["xy"]))), "tram")
        )
    if len({g for _, _, g, *_ in cases}) != len(cases):
        raise ValueError("Repeated treatment group")
    return cases, groups


def gates():
    with TransitNetwork(SHARED / "network") as n:
        g = n._graph("2023-11-21")
        routes = np.array([r["mode"] in ("metro", "rer", "train") for r in n.routes])
        ids = np.unique(g[routes[g[:, 5]], 2])
        points = defaultdict(list)
        for i in ids:
            points[n.stops[i]["parent"].split(":")[-1]].append(n._positions[i])
        return {
            k: xy
            for k, xy in zip(
                points, project([np.mean(v, axis=0) for v in points.values()])
            )
        }


class Geography:
    def __init__(self, stocks):
        east, north, zones, people, _ = zip(*read_grid())
        self.xy = project(coordinates(east, north, 3035))
        self.stocks = stocks
        self.zones, self.index = np.unique(zones, return_inverse=True)
        self.res = np.array(people) / np.bincount(self.index, people)[self.index].clip(
            1
        )
        self.job = 0.5 * self.res + 0.5 / np.bincount(self.index)[self.index]
        self.tree = cKDTree(self.xy)

    def density(self, year):
        # Forecast geography never interpolates from an anchor after the baseline.
        levels = self.stocks[min(year, 2023)]
        totals = np.array([levels.get(z, [0] * 4) for z in self.zones])
        if year == 2024:
            totals[:, 2:] = np.array(
                [self.stocks[2024].get(z, [0] * 4)[2:] for z in self.zones]
            )
        return self.res * totals[self.index, 0] + self.job * (
            totals[self.index, 2] + 3 * totals[self.index, 3]
        )

    def exposure(self, a, b, edge, year):
        # Compare the same set of small cells on both sides. Added access
        # cannot count an already served neighbourhood twice.
        old = np.array(a["xy"])
        new = np.array(b["xy"])[edge]
        radius = 950 if b["mode"] == "tram" else 650
        cells = np.unique(
            np.concatenate(self.tree.query_ball_point(np.vstack([old, new]), radius))
        ).astype(int)
        prior = cKDTree(old).query(self.xy[cells])[0]
        after = cKDTree(new).query(self.xy[cells])[0]
        first = np.maximum(0, 1 - prior / radius)
        gain = np.maximum(0, 1 - after / radius - first)
        weights = self.density(year)[cells]
        inc = weights * gain
        z = Counter()
        for i, s in zip(self.index[cells], inc):
            if s > 0:
                z[str(self.zones[i])] += float(s)
        return float(inc.sum() / max(1, weights @ first)), dict(z.most_common(5))


def stable(panel, groups, y, exclude):
    peers = {}
    base = panel[max(2023, y - 1)]["routes"]
    for k, r in base.items():
        group = groups.get(k)
        if not group or group in exclude or r["mode"] != "bus":
            continue
        if y >= 2024:
            s = panel[y]["routes"].get(k)
            if (
                not s
                or not 0.85 < s["runs"] / r["runs"] < 1.15
                or change(r, s)
                or change(s, r)
            ):
                continue
            if np.mean(cKDTree(s["xy"]).query(r["xy"])[0] < 220) < 0.9:
                continue
        elif r["operator"] != "RATP":
            continue
        peers[group] = np.mean(r["xy"], axis=0)
    return peers
