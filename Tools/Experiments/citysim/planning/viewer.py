"""Local observation and limited run controls for the regional dashboard."""

import fcntl
import gzip
import json
import os
import re
import subprocess
import sys
from collections import defaultdict
from functools import lru_cache
from pathlib import Path

import numpy as np

from . import DATA

RUN_ID = re.compile(r"\d{8}-\d{6}-[a-f0-9]{6}")
_child = None


def geography(root):
    from shapely import union_all
    from shapely.geometry import LineString, shape

    from ..gtfs.census import BOUNDARIES
    from ..rail.search import write

    path = root / "planning/map.json"
    if path.is_file():
        return json.loads(path.read_text())
    by = defaultdict(list)
    with gzip.open(root / "demand" / BOUNDARIES) as f:
        for row in json.load(f)["features"]:
            dept = row["properties"].get("departement")
            if (
                dept in {"75", "77", "78", "91", "92", "93", "94", "95"}
                and row["properties"]["code"] != "75056"
            ):
                by[dept].append(shape(row["geometry"]))
    zones = {}
    for dept, parts in by.items():
        area = union_all(parts).simplify(0.001)
        zones[dept] = [
            np.round(np.array(p.exterior.coords)[:, ::-1], 5).tolist()
            for p in getattr(area, "geoms", [area])
            if p.geom_type == "Polygon"
        ]
    rivers = []
    water = root / "streets/rivers.json"
    if water.exists():
        for points in json.loads(water.read_text()):
            if len(points) > 1:
                line = LineString(points)
                if line.length > 0.004:
                    rivers.append(list(line.simplify(0.0005).coords))
    data = {"zones": zones, "rivers": rivers}
    path.parent.mkdir(exist_ok=True)
    write(path, data)
    return data


def locked(root):
    if not (root / "writer.lock").exists():
        return False
    with (root / "writer.lock").open("a") as f:
        try:
            fcntl.flock(f, fcntl.LOCK_EX | fcntl.LOCK_NB)
            return False
        except BlockingIOError:
            return True


def read_state(root, ident=None):
    if not ident:
        if not (root / "latest.json").exists():
            return None
        ident = json.loads((root / "latest.json").read_text())["id"]
    if not isinstance(ident, str) or not RUN_ID.fullmatch(ident):
        raise ValueError("Invalid search ID")
    return json.loads((root / ident / "state.json").read_text())


def status(root, source, q):
    active = read_state(root)
    run = read_state(root, q.get("id")) if q.get("id") else active
    busy = locked(root)
    latest = active["id"] if active else None
    if (
        run
        and run["status"] in ("running", "paused")
        and (not busy or run["id"] != latest)
    ):
        run["status"] = "interrupted"
        run["active"] = []
    if run and run.get("identity", {}).get("source", source) != source:
        raise ValueError("Experiment belongs to a different regional feed")
    runs = sorted(
        [
            x.parent.name
            for x in root.glob("*/state.json")
            if RUN_ID.fullmatch(x.parent.name)
        ],
        reverse=True,
    )
    if run and q.get("since") == f"{run['id']}/{run['revision']}/{run['status']}":
        return {"unchanged": True, "latest": latest, "busy": busy, "runs": runs}
    return {"run": run, "latest": latest, "busy": busy, "runs": runs}


def command(root, body):
    global _child
    from . import options

    if not isinstance(body, dict):
        raise TypeError("Invalid planning command")
    action = body.get("action")
    if action in ("start", "invest"):
        investment = action == "invest"
        if (
            root != DATA
            or locked(root)
            or locked(root.parent / "investment")
            or (_child and _child.poll() is None)
        ):
            raise ValueError(
                "A planning run is already active or this feed is read-only"
            )
        keys = {"seed"} if investment else options().keys()
        if set(body) - {"action"} - keys:
            raise ValueError("Unsupported search option")
        if investment:
            if (
                type(body.get("seed")) is not int
                or not 10000 <= body["seed"] <= 9999999
            ):
                raise ValueError("Supply a seed between 10000 and 9999999")
            config = {"seed": body["seed"]}
            root = root.parent / "investment"
        else:
            config = options(**{k: body[k] for k in keys if k in body})
        root.mkdir(parents=True, exist_ok=True)
        args = [
            sys.executable,
            "-u",
            "-m",
            "citysim.investment" if investment else "citysim.planning",
        ]
        for k, v in config.items():
            args.extend(("--" + k, str(v)))
        with (root / "process.log").open("ab") as f:
            _child = subprocess.Popen(
                args,
                cwd=Path(__file__).resolve().parents[2],
                stdout=f,
                stderr=subprocess.STDOUT,
                env={
                    **os.environ,
                    "VECLIB_MAXIMUM_THREADS": "1",
                    "OPENBLAS_NUM_THREADS": "1",
                },
            )
        return {"ok": True}
    if action not in ("pause", "resume", "stop"):
        raise ValueError("Unknown planning command")
    state = read_state(root)
    if (
        not state
        or body.get("id") != state["id"]
        or not locked(root)
        or state["status"] not in ("paused", "running")
    ):
        raise ValueError("This search is no longer running")
    tmp = root / state["id"] / "command.tmp"
    tmp.write_text(action)
    tmp.replace(tmp.with_suffix(""))
    return {"ok": True}


@lru_cache(2)
def residents(path, window):
    with np.load(path / "control.npz", allow_pickle=False) as z:
        base = z[window]
    src = path.parent.parent / ("morning.npz" if window == "am" else "day/evening.npz")
    with np.load(src, allow_pickle=False) as z:
        q = z["requests"]
        meta = json.loads(str(z["meta"]))
        run = read_state(path.parent, path.name)
        if (
            len(q) != len(base)
            or meta["timetable"] != run["identity"]["source"]
            or meta.get("plan_hash", run["identity"]["plans"][int(window == "pm")])
            != run["identity"]["plans"][int(window == "pm")]
        ):
            raise ValueError("Commute plans changed")
    return base, q, json.loads((path.parent.parent / "demand/zones.json").read_text())


def person(root, args):
    state = read_state(root, args["id"])
    trial = int(args["trial"])
    window = args["window"]
    if window not in ("am", "pm") or not any(
        p["id"] == trial and "base" in p["results"] for p in state["trials"]
    ):
        raise ValueError("Select a completed weekday trial")
    folder = root / state["id"]
    a, q, names = residents(folder, window)
    with np.load(folder / f"delta-{trial}.npz", allow_pickle=False) as z:
        b = a + z[window]
    key = args["who"]
    if key in ("gain", "loss"):
        change = a[:, 0] - b[:, 0]
        ids = np.flatnonzero(
            (a[:, 0] >= 0)
            & (b[:, 0] >= 0)
            & ((change > 0) if key == "gain" else (change < 0))
        )
        if not len(ids):
            raise ValueError("No matching journey")
        # Show a typical affected trip, avoiding the extremes.
        i = int(ids[np.argsort(change[ids], kind="stable")[len(ids) // 2]])
    else:
        i = int(key)
    if not 0 <= i < len(a):
        raise ValueError(f"Choose a journey from 0 to {len(a) - 1}")
    return {
        "id": i,
        "origin": names[str(q[i, 0])]["name"],
        "destination": names[str(q[i, 1])]["name"],
        "depart": int(q[i, 4]),
        "before": a[i].tolist(),
        "after": b[i].tolist(),
        "count": len(a),
    }
