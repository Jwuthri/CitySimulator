"""Cut the 2023 service back to each historic network, including the staggered opening."""

import numpy as np

from ..activity import SHARED as BASE
from ..activity import TARGETS as LATER
from ..activity.rail import service
from ..gtfs import TransitNetwork
from ..line11 import BEFORE
from . import GATES, SHARED, targets


def services():
    with TransitNetwork(BASE / "network") as n:
        g = n._graph(BEFORE)
        rail = np.array(
            [
                r["mode"] in ("metro", "rer", "train") and r["agency"] != "TER"
                for r in n.routes
            ]
        )
        road = np.array([r["mode"] in ("bus", "tram") for r in n.routes])
        feeders = np.bincount(
            g[(g[:, 6] & 1 == 0) & road[g[:, 5]], 2], minlength=len(n.stops)
        )
        g = g[rail[g[:, 5]]]
        route = np.array([r["name"] if r["mode"] == "metro" else "" for r in n.routes])[
            g[:, 5]
        ]
        station = np.array(["M" + s["parent"].split(":")[-1] for s in n.stops])

        def touching(keys):
            return np.isin(station[g[:, 2]], list(keys)) | np.isin(
                station[g[:, 3]], list(keys)
            )

        keep = ~(np.isin(route, ["4", "12"]) & touching(LATER))
        pre = service(n, g[keep & ~((route == "14") & touching(GATES))], feeders)
        # Porte de Clichy opened later. Trains pass through without a stop.
        skip = keep & (route == "14") & touching(["M71545"])
        arrive = g[skip & (station[g[:, 3]] == "M71545")]
        leave = g[skip & (station[g[:, 2]] == "M71545")]
        arrive = arrive[np.argsort(arrive[:, 4])]
        leave = leave[np.argsort(leave[:, 4])]
        if not np.array_equal(arrive[:, 4], leave[:, 4]):
            raise ValueError("Unmatched through trip")
        arrive[:, [1, 3]] = leave[:, [1, 3]]
        arrive[:, 6] = (arrive[:, 6] & 1) | (leave[:, 6] & 2)
        opening = service(n, np.vstack([g[keep & ~skip], arrive]), feeders)
        spring = service(n, g[keep], feeders)
    if set(pre.net.keys) & GATES.keys() != SHARED:
        raise ValueError("Unexpected pre-opening gates")
    result = {"train": pre, "opening": opening, "spring": spring}
    for name, s in result.items():
        served = {k for k in GATES if s.net.service.get(("14", k), 0)}
        if served != (set() if name == "train" else set(targets(name))):
            raise ValueError(name)
    return result
