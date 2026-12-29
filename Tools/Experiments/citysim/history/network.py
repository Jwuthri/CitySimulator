"""Reconstruct two service states and identify the 2011 RATP stations."""

import json

import numpy as np
from scipy.optimize import linear_sum_assignment
from scipy.spatial.distance import cdist

from ..activity import SHARED, TARGETS
from ..activity.rail import service
from ..gtfs import TransitNetwork
from ..gtfs.census import project
from ..line11 import BEFORE
from ..tours import GATES as NORTH
from . import DATA, GATES


def services():
    with TransitNetwork(SHARED / "network") as n:
        g = n._graph(BEFORE)
        types = np.array([r["mode"] for r in n.routes])
        feeders = np.bincount(
            g[(g[:, 6] & 1 == 0) & np.isin(types[g[:, 5]], ["bus", "tram"]), 2],
            minlength=len(n.stops),
        )
        rail = np.isin(types, ["metro", "rer", "train"]) & np.array(
            [r["agency"] != "TER" for r in n.routes]
        )
        g = g[rail[g[:, 5]]]
        routes = np.array(
            [r["name"] if r["mode"] == "metro" else "" for r in n.routes]
        )[g[:, 5]]
        areas = np.array(["M" + s["parent"].split(":")[-1] for s in n.stops])

        def cut(lines, keys):
            return np.isin(routes, lines) & (
                np.isin(areas[g[:, 2]], list(keys))
                | np.isin(areas[g[:, 3]], list(keys))
            )

        keep = ~(cut(["14"], NORTH) | cut(["4", "12"], TARGETS))
        nets = {
            "train": service(n, g[keep & ~cut(["4", "12"], GATES)], feeders),
            "after": service(n, g[keep], feeders),
        }
        if set(nets["train"].net.keys) & GATES.keys() or set(
            nets["after"].net.keys
        ) - set(nets["train"].net.keys) != set(GATES):
            raise ValueError("Check the two terminal cuts")
        return nets


def match(net):
    rows = list(json.loads((DATA / "train.json").read_bytes())["freq"].values())
    # The map labels the latitude field longitude and vice versa.
    xy = project([[r["longitude"], r["latitude"]] for r in rows])
    ids = [i for i, k in enumerate(net.keys) if k[0] == "M"]
    distance = cdist(xy, net.xy[ids])
    matches = np.array(
        [
            [
                any(
                    net.service.get((str(l).replace("bis", "B"), net.keys[i]), 0)
                    for l in r["lines"]
                )
                for i in ids
            ]
            for r in rows
        ]
    )
    a, b = linear_sum_assignment(np.where(matches, distance, 1e7))
    if (
        len(a) != 300
        or not matches[a, b].all()
        or distance[a, b].max() > 250
        or {rows[i]["name"] for i in set(range(len(rows))) - set(a)}
        != {"Funiculaire Gare haute"}
    ):
        raise ValueError("Review 2011 RATP station matches")
    return {
        net.keys[ids[j]]: {
            "name": rows[i]["name"],
            "annual": int(rows[i]["trafic"]),
            "metres": round(distance[i, j]),
            "compatible": bool(matches[i, j]),
        }
        for i, j in zip(a, b)
    }
