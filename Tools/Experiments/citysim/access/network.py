"""Scheduled rail with and without T11 and directed, single-ride feeder connections."""

from dataclasses import dataclass

import numpy as np
from scipy.spatial import cKDTree

from ..activity import SHARED
from ..activity import TARGETS as LATER
from ..activity.rail import service
from ..gtfs import TransitNetwork
from ..gtfs.census import project
from ..line11 import BEFORE
from ..tours import GATES as NORTH
from . import GATES, METRO


@dataclass
class Bus:
    xy: np.ndarray
    tree: cKDTree
    departures: np.ndarray
    arrival: np.ndarray
    gate: np.ndarray
    route: np.ndarray
    names: dict


def feeders(g, bus_xy, net, route_names):
    # An arc boards at its first stop and alights downstream on the same trip.
    # Match each alighting stop to the closest station entrance proxy.
    dist, station = cKDTree(net.xy).query(bus_xy)
    g = g[np.argsort(g[:, 7])]
    end = np.flatnonzero((dist[g[:, 3]] <= 300) & ((g[:, 6] & 2) == 0))
    stops, reverse = np.unique(g[:, 2], return_inverse=True)
    links = []
    for offset in range(18):
        dst = end[end >= offset]
        src = dst - offset
        valid = (
            (g[src, 4] == g[dst, 4])
            & ((g[src, 6] & 1) == 0)
            & (g[dst, 1] - g[src, 0] <= 1800)
        )
        src = src[valid]
        dst = dst[valid]
        alight = g[dst, 3]
        # Keep only the first opportunity to alight at a given gate.
        links.append(
            np.column_stack(
                [
                    reverse[src] * 200000 + g[src, 0],
                    g[dst, 1] + np.ceil(dist[alight] * 1.25 / 1.2) + 90,
                    station[alight],
                    g[src, 5],
                ]
            ).astype("i8")
        )
    links = np.concatenate(links)
    order = np.lexsort((links[:, 1], links[:, 2], links[:, 0]))
    links = links[order]
    keep = np.r_[True, (np.diff(links[:, 0]) != 0) | (np.diff(links[:, 2]) != 0)]
    d, a, k, r = links[keep].T
    return Bus(
        bus_xy[stops],
        cKDTree(bus_xy[stops]),
        d,
        a.astype("i4"),
        k.astype("i4"),
        r.astype("i4"),
        route_names,
    )


def networks():
    with TransitNetwork(SHARED / "network") as n:
        g = n._graph(BEFORE)
        types = np.array([r["mode"] for r in n.routes])
        names = np.array([r["name"] for r in n.routes])
        area = np.array(["M" + s["parent"].split(":")[-1] for s in n.stops])
        rail = np.isin(types, ["metro", "rer", "train"]) & np.array(
            [r["agency"] != "TER" for r in n.routes]
        )
        t11 = (names == "T11") & (types == "tram")
        road = np.isin(types, ["bus", "tram"]) & ~t11
        freq = np.bincount(
            g[road[g[:, 5]] & (g[:, 6] & 1 == 0), 2], minlength=len(n.stops)
        )
        graph = g[(rail | t11)[g[:, 5]]]

        def cut(lines, keys):
            routes = np.isin(names, lines) & (types == "metro")
            return routes[graph[:, 5]] & (
                np.isin(area[graph[:, 2]], list(keys))
                | np.isin(area[graph[:, 3]], list(keys))
            )

        keep = ~(cut(["14"], NORTH) | cut(["4", "12"], LATER))
        extended = service(n, graph[keep], freq)
        pre = service(n, graph[keep & ~t11[graph[:, 5]]], freq)
        without8 = service(
            n, graph[keep & ~t11[graph[:, 5]] & ~cut(["8"], [METRO])], freq
        )
        if (
            GATES.keys() & set(pre.net.keys)
            or set(extended.net.keys) - set(pre.net.keys) != set(GATES) | {"S72641"}
            or set(pre.net.keys) - set(without8.net.keys) != {METRO}
        ):
            raise ValueError(
                "Review station cuts including the shared RER B interchange at Le Bourget"
            )
        arcs = g[(types == "bus")[g[:, 5]]]
        points = project(n._positions)
        names = {int(i): str(names[i]) for i in np.flatnonzero(types == "bus")}
        out = feeders(arcs, points, extended.net, names)
        # Reverse the timetable around 30:00 for latest feasible home arrivals.
        arcs[:, [0, 1]] = 108000 - arcs[:, [1, 0]]
        arcs[:, [2, 3]] = arcs[:, [3, 2]]
        arcs[:, 6] = ((arcs[:, 6] & 1) << 1) | (arcs[:, 6] >> 1)
        arcs[:, 7] *= -1
        back = feeders(arcs, points, extended.net, names)
        bus = out, back
    return {"before": pre, "after": extended, "no8": without8}, bus
