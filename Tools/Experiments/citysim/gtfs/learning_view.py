"""Read-only presentation of completed experiments. Never advances the clock."""

import json
from pathlib import Path

import numpy as np

from .importer import clock


def overview(n, folder):
    d = Path(folder)
    if not (d / "report.json").is_file():
        raise ValueError("Run the workday experiment described in PASSENGERS.md first.")
    report = json.loads((d / "report.json").read_text())
    if report["meta"]["timetable"] != n.meta["sha256"]:
        raise ValueError("This experiment used a different timetable.")
    # With identical supply and requests each day, the fixed control is
    # deterministic. Confirm the stored reference if a paired run exists.
    control = d.parent / "learning-fixed/report.json"
    report["verified_control"] = False
    if control.is_file():
        other = json.loads(control.read_text())
        if (
            other["meta"] == report["meta"]
            and other["config"]["review"] == 0
            and all(other["config"][k] == report["config"][k] for k in ("seed", "overrides"))
            and len(other["days"]) >= len(report["days"])
        ):
            fields = ("arrived", "affected", "missed", "denied", "crowded_segments", "mean_wait", "late")
            report["verified_control"] = all(
                r[k] == report["days"][0][k] for r in other["days"] for k in fields
            )
    last = np.load(d / f"day-{len(report['days']):04d}.npy", mmap_mode="r")
    picks = []
    for k, label in [
        (1, "Earlier"),
        (2, "Later"),
        (3, "New route"),
        (4, "Walk"),
        (5, "Bike"),
        (6, "Drive"),
    ]:
        ids = np.flatnonzero(last["choice"] == k)
        if len(ids):
            first = np.load(d / "day-0001.npy", mmap_mode="r")
            preferred = ids[(first["denied"][ids] > 0) & (last["arrival"][ids] >= 0)]
            picks.append({"id": int(preferred[0] if len(preferred) else ids[0]), "label": label})
    report["examples"] = picks
    return report


class Diary:
    def __init__(self, n, p, folder):
        from .choices import MODES, OPTIONS

        self.modes = MODES
        self.options = OPTIONS
        self.n = n
        self.p = p
        d = Path(folder)
        self.folder = d
        report = json.loads((d / "report.json").read_text())
        if report["meta"] != p.meta:
            raise ValueError("Mismatched morning plans")
        self.days = len(report["days"])
        with np.load(d / "state.npz", allow_pickle=False) as z:
            for k in ("first", "last", "legs", "depart", "arrival", "mode", "target"):
                setattr(self, k, z[k])
        self.zones = json.loads((d.parent / "demand/zones.json").read_text())

    def person(self, i):
        if not 0 <= i < len(self.p.requests):
            raise ValueError("No passenger with this ID")
        home, work = map(str, self.p.requests[i, :2])
        entries = []
        for day in range(1, self.days + 1):
            row = np.load(self.folder / f"day-{day:04d}.npy", mmap_mode="r")[i]
            k = int(row["choice"])
            arr = int(row["arrival"])
            mode = self.modes[self.mode[i, k]]
            first, last = self.first[i, k], self.last[i, k]
            path = []
            for b, e, _ in self.legs[first:last]:
                r = self.n.routes[self.p.graph[b, 5]]
                path.append(
                    {
                        "line": r["mode"] + " " + r["name"],
                        "route": r["id"],
                        "origin": self.n.stops[self.p.graph[b, 2]]["name"],
                        "destination": self.n.stops[self.p.graph[e, 3]]["name"],
                    }
                )
            entries.append(
                {
                    "day": day,
                    "choice": self.options[k],
                    "mode": mode,
                    "path": path,
                    "depart": clock(self.depart[i, k]),
                    "arrival": clock(arr) if arr >= 0 else None,
                    "status": {-1: "No itinerary", -2: "No access", -3: "Stranded"}.get(arr, "Arrived"),
                    "scheduled": clock(self.arrival[i, k]) if self.arrival[i, k] >= 0 else None,
                    "late": bool(arr > self.target[i]),
                    "wait": int(row["wait"]),
                    "missed": int(row["missed"]),
                    "denied": int(row["denied"]),
                    "crowding": int(row["pressure"]) / 10,
                    "before": round(float(row["before"]) / 60, 1),
                    "after": round(float(row["after"]) / 60, 1),
                }
            )
        return {
            "id": i,
            "home": self.zones.get(home, {}).get("name", home),
            "work": self.zones.get(work, {}).get("name", work),
            "target": clock(self.target[i]),
            "days": entries,
        }
