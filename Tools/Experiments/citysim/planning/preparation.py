"""Reuse the station study to build sparse changes to the commute itineraries."""

import hashlib
import json
from pathlib import Path

import numpy as np

from ..gtfs.assignment import scan
from ..rail import DATA as RAIL
from ..rail.engine import RailLab, touched
from . import DATA


def group(n, g):
    # Reserve one extra platform in all variants. The budget permits one station.
    direction = n._trips["direction"][g[:, 4] % len(n._trips)]
    return ((g[:, 5] * (len(n.stops) + 1) + g[:, 2]) * 4 + direction).astype("i4")


def skeleton(n, g, ptr, legs, arr):
    a, b = legs[:, :2].T
    table = np.column_stack((group(n, g[a]), g[b, 3], legs[:, 2])).astype("i4")
    walk = np.full(len(arr), -1, "i4")
    used = np.diff(ptr) > 0
    walk[used] = arr[used] - g[b[ptr[1:][used] - 1], 1]
    if (walk[used] < 0).any():
        raise ValueError("Negative egress time")
    return {"ptr": ptr.astype("i4"), "legs": table, "walk": walk}


def rail_input(lab):
    source = RAIL / "report.json"
    if not source.exists():
        return [], None
    data = json.loads(source.read_text())
    meta = data["study"]["meta"]
    if (
        meta["source"] != lab.n.meta["sha256"]
        or meta["plans"] != [p.meta["plan_hash"] for p in lab.plans]
        or meta["seconds"] != lab.seconds
    ):
        raise ValueError("Rebuild the rail study for these plans and a 60-second stop")
    return [r["proposal"] for r in data["results"][:3]], meta


def prepare_stops(lab, folder=DATA, workers=4, log=print):
    proposals, meta = rail_input(lab)
    cache = Path(folder) / "stations"
    cache.mkdir(parents=True, exist_ok=True)
    changes = {}
    for h in proposals:
        site = h["site"]
        ident = str(h["id"])
        name = "station-" + ident
        path = RAIL / ("trial-" + ident + ".npz")
        if not path.exists():
            raise ValueError("Missing paired rail results")
        key = hashlib.sha256(
            json.dumps([meta, h], sort_keys=True).encode() + path.read_bytes()
        ).hexdigest()
        dest = cache / (key + ".npz")
        changes[name] = []
        if not dest.exists():
            bundle = {}
            with np.load(path, allow_pickle=False) as z:
                for peak, p in enumerate(lab.plans):
                    g, links, _, dist, later, rows = lab.experiment(site, peak)
                    # The saved full scan identified all passengers using the added stop.
                    # Replan those, changed trips and through-riders. Others retain
                    # their line/platform choices and will rebook on each new timetable.
                    changed = touched(p, np.zeros(len(dist), bool), later, rows)
                    window = ("am", "pm")[peak]
                    ids = np.union1d(
                        changed,
                        np.flatnonzero(
                            z[window + "_users"] | (z[window + "_seconds"] != 0)
                        ),
                    )
                    log(
                        f"Preparing {site['name']} · {window.upper()} · {len(ids):,} affected journeys"
                    )
                    ptr, legs, arr = scan(
                        g, p.requests[ids], links, p.meta["horizon"], workers
                    )
                    payload = skeleton(lab.n, g, ptr, legs, arr)
                    payload["ids"] = ids
                    bundle.update({str(peak) + k: v for k, v in payload.items()})
            tmp = dest.with_suffix(".part.npz")
            np.savez_compressed(tmp, **bundle)
            tmp.replace(dest)
        with np.load(dest, allow_pickle=False) as z:
            for peak in range(2):
                changes[name].append(
                    {k[1:]: z[k] for k in z if k.startswith(str(peak))}
                )
    return proposals, changes


if __name__ == "__main__":
    from ..gtfs import TransitNetwork

    with TransitNetwork() as network:
        lab = RailLab(network)
        proposals, changes = prepare_stops(lab)
        print(list(changes))
