"""Read-only, bounded inspection of one completed regional day."""

import json

import numpy as np

from .population import MODES, ROLES


def diary(folder, data, who, trial):
    if not 0 <= who < data["representatives"]:
        raise ValueError("Unknown representative")
    person = np.load(folder / "people.npy", mmap_mode="r")[who]
    anchor = np.load(folder / "anchor.npy", mmap_mode="r")
    local = np.load(folder / "local.npy", mmap_mode="r")
    home, job = person["home"], person["dest"]
    role = person["role"]
    night = role == 4
    activity = "School" if role == 2 else "Work"
    names = data["names"]
    events = []
    times = np.load(folder / (trial["key"] + ".npy"), mmap_mode="r")[who]
    where = job if night else home
    jobmode = MODES[person["mode"]]
    shopmode = "Car" if person["shop_car"] else "Cycle"
    state = activity if night else "Home"
    t = 0

    def add(a, b, title, location):
        if b > a and a < 86400:
            events.append([int(a), int(min(b, 86400)), title, location])

    for i in [0, 4, 5, 3] if night else range(8):
        a, b = map(int, times[i])
        if a < 0:
            continue
        add(t, a, state, names[anchor[where]])
        if i in (0, 3):
            out = (i == 0) != night
            target = job if out else home
            state = activity if out else "Home"
            mode = jobmode
            if mode == "Transit" and a == b:
                t = b
                state = "Disrupted"
                break
        elif i in (1, 2):
            target = local[3, job] if i == 1 else job
            state = "Lunch" if i == 1 else activity
            mode = "Walk"
        else:
            target = local[1 if i == 4 else 2, home] if i % 2 == 0 else home
            state = {4: "Shopping", 6: "Leisure"}.get(i, "Home")
            mode = shopmode if i in (4, 5) else "Cycle"
        add(a, b, mode, "To " + names[anchor[target]])
        t = b
        where = target
    add(t, 86400, state, names[anchor[where]])
    return {
        "id": who,
        "household": int(person["household"]),
        "weight": int(person["weight"]),
        "role": ROLES[role],
        "income": ["Lower", "Middle", "Upper"][person["income"]],
        "home": names[anchor[home]],
        "events": events,
    }


def snapshot(folder, data, trial, area):
    key = data["trials"][trial]["key"]
    with np.load(folder / (key + "-areas.npz")) as z:
        occ, stats = z["occ"], z["stats"]
    with np.load(folder / f"policy-{trial}.npz") as z:
        power = z["off"]
        coverage = occ.sum(axis=2) - occ[:, :, 6]
        water = z["pumps"] * coverage
        affected = power * coverage
        signals = z["dark"]
        hospitals = z["restricted"]
        scope = range(len(power)) if area == -1 else [area]
        districts = np.flatnonzero(power.any(axis=1))
        details = []
        for j in districts:
            details.append(
                {
                    "area": int(j),
                    "hours": float(z["blackout"][j]),
                    "water": float(z["water"][j]),
                    "offline": np.flatnonzero(power[j]).tolist(),
                    "pumps": np.flatnonzero(z["pumps"][j]).tolist(),
                    "signals": np.flatnonzero(signals[j]).tolist(),
                    "hospital": np.flatnonzero(hospitals[j]).tolist(),
                }
            )
        # Pick once from the uncontrolled incident. A different branch
        # must not silently show a different patient.
        with (
            np.load(folder / "incidents.npz") as medical,
            np.load(folder / "policy-0.npz") as original,
            np.load(folder / "policy-1.npz") as failure,
        ):
            elapsed = z["response"] + z["wait"]
            reference = original["response"] + original["wait"]
            incident = failure["response"] + failure["wait"]
            waiting = int(np.count_nonzero(z["wait"]))
            call = None
            if len(incident):
                i = int(np.argmax(incident - reference))
                call = {
                    "id": i,
                    "area": int(medical["zone"][i]),
                    "time": int(medical["time"][i]),
                    "severity": int(medical["severity"][i]),
                    "response": int(z["response"][i]),
                    "queue": int(z["wait"][i]),
                    "difference": int(elapsed[i] - reference[i]),
                    "unprotected": int(incident[i] - reference[i]),
                }
    return {
        "occ": occ[scope].sum(axis=0).tolist(),
        "stats": stats[scope].sum(axis=0).tolist(),
        "power": affected[scope].sum(axis=0).tolist(),
        "water": water[scope].sum(axis=0).tolist(),
        "districts": details,
        "call": call,
        "waiting": waiting,
    }


def query(root, timetable, path, args):
    folder = root / "day/lab"
    if not (folder / "report.json").is_file():
        raise ValueError(
            "Run python3 -m citysim.day prepare and python3 -m citysim.day plan first."
        )
    data = json.loads((folder / "report.json").read_text())
    if data["meta"]["timetable"] != timetable or data["meta"]["paths"] != json.loads(
        (root / "streets/paths.json").read_text()
    ):
        raise ValueError(
            "This experiment used a different street network or timetable."
        )
    if path == "/day-data":
        return data
    trial = int(args.get("trial", data["chosen"]))
    if not 0 <= trial < len(data["trials"]):
        raise ValueError("Unknown branch")
    if path == "/day-area":
        area = int(args.get("area", -1))
        if area < -1 or area >= len(data["codes"]):
            raise ValueError("Unknown area")
        return snapshot(folder, data, trial, area)
    if path == "/day-person":
        return diary(
            folder,
            data,
            int(args.get("id", data["examples"][0])),
            data["trials"][trial],
        )
    raise ValueError("Unknown day endpoint")
