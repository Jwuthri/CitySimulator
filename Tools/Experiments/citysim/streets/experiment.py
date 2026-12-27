"""Reproduce the last learned morning and branch from the saved evening beliefs."""

import json

import numpy as np

from ..gtfs import HOME
from ..gtfs.choices import CAR, WALK
from ..gtfs.learning import Workdays
from . import ROOT
from .queues import BIN, BINS, START
from .traffic import Streets


def line_stats(w, lag, load):
    g = w.p.graph
    buses = np.array([r["mode"] == "bus" for r in w.n.routes])[g[:, 5]]
    order = w.ix[0][buses[w.ix[0]]]
    if not len(order):
        return []
    last = order[np.r_[np.diff(g[order, 4]) != 0, True]]
    routes = g[last, 5]
    counts = np.bincount(routes, minlength=len(w.n.routes))
    total = np.bincount(routes, weights=lag[last])
    late = np.bincount(routes, weights=lag[last] >= 60)
    changed = np.bincount(g[buses, 5], weights=load[buses] * (lag[buses] > 0))
    lines = []
    for i in np.flatnonzero(counts):
        r = w.n.routes[i]
        lines.append(
            {
                "id": r["id"],
                "name": r["name"],
                "trips": int(counts[i]),
                "seconds": round(total[i] / counts[i], 2),
                "late": int(late[i]),
                "exposure": int(changed[i]),
            }
        )
    return sorted(lines, key=lambda x: (-x["late"], -x["seconds"]))


def paired(w, streets, chosen, output):
    """All choices fixed. Only the ability of new drivers to consume capacity changes."""
    streets.control = True
    base, _ = streets.run(w, chosen)
    streets.control = False
    new, stats = streets.run(w, chosen, capture=True)
    volume, area, lag, delta = streets.snapshot
    m = w.menu
    k = w.ids, chosen
    weight = w.weight
    drivers = chosen == CAR
    transit = chosen < WALK
    common = (base[0] >= 0) & (new[0] >= 0)
    moved = new[0] - base[0]
    count = lambda x: int(np.count_nonzero(x)) * weight

    def metrics(x):
        return {
            "missed": count(transit & (x[2] > 0)),
            "denied": int(x[7].sum()),
            "stranded": count(x[0] == -3),
            "late": count(transit & (x[0] > m.target)),
            "arrived": count(transit & (x[0] >= 0)),
        }

    if np.any(new[6] > w.limit):
        raise RuntimeError("Bus delay replay exceeded vehicle capacity")
    lines = line_stats(w, lag, new[6])
    report = dict(
        timetable=w.n.meta["sha256"],
        date=w.p.meta["day"],
        day=len(w.steps),
        network=streets.network,
        paths=streets.meta,
        cycle=streets.cycle,
        start=START,
        bin=BIN,
        bins=BINS,
        background=streets.n * weight,
        same_anchor=count(streets.d.km[: streets.n] == 0),
        before=metrics(base),
        after=metrics(new),
        lines=lines,
        baseline_minutes=round(float(streets.base[: streets.n].mean()) / 60, 3),
        seconds=round(float(delta.mean()), 2),
        over_five=count(delta >= 300),
        transit=count(transit),
        later=count(common & transit & (moved > 0)),
        earlier=count(common & transit & (moved < 0)),
        transit_hours=round(float(moved[common & transit].sum()) * weight / 3600, 2),
        late_trips=sum(l["late"] for l in lines),
        trips=sum(l["trips"] for l in lines),
        driver_seconds=round(float(moved[drivers].mean()), 2) if drivers.any() else None,
        **stats,
    )
    # Retain individual paired outcomes and original graph ordering for Python analysis.
    np.savez_compressed(
        output / "people.npz",
        choice=chosen,
        depart=m.depart[k],
        before=base[0],
        after=new[0],
        wait_before=base[1],
        wait_after=new[1],
        missed_before=base[2],
        missed_after=new[2],
        lag=lag,
        driver_delta=delta,
    )
    np.savez_compressed(
        output / "links.npz", base=streets.area, test=area, old=streets.volume, new=volume
    )
    del streets.snapshot
    return report


def write(output, report):
    tmp = output / "report.tmp"
    tmp.write_text(json.dumps(report, ensure_ascii=False, allow_nan=False))
    tmp.replace(output / "report.json")


def compare(
    n, p, folder=ROOT, checkpoint=HOME / "learning", days=20, cycle=80, output=None, profile=None
):
    if days < 0:
        raise ValueError("Expected a nonnegative number of days")
    output = output or folder / ("impact" if profile is None else "calibrated")
    if output.exists() and any(output.iterdir()):
        raise FileExistsError("Use a new output folder for each experiment")
    output.mkdir(exist_ok=True, parents=True)
    motorists = json.loads((HOME / "demand/motorists.json").read_text())

    def branch():
        return Workdays.restore(n, p, motorists, checkpoint)

    w = branch()
    chosen = np.load(checkpoint / f"day-{len(w.steps):04d}.npy")["choice"].copy()
    streets = Streets(w, folder, cycle, profile=profile)
    report = paired(w, streets, chosen, output)
    report.update(days=[], horizon=days, calibration=streets.profile)
    write(output, report)
    print({k: v for k, v in report.items() if k not in ("lines", "network", "paths")}, flush=True)
    control = branch()
    for i in range(days):
        a, b = control.chosen, w.chosen

        def count(mask):
            return int(np.count_nonzero(mask)) * w.weight

        modes = control.menu.mode[w.ids, a] != w.menu.mode[w.ids, b]
        depart = control.menu.depart[w.ids, a] != w.menu.depart[w.ids, b]
        streets.control = True
        ref = control.step(output / "control", streets=streets)
        streets.control = False
        test = w.step(output / "feedback", streets=streets)
        row = {
            "control": ref,
            "feedback": test,
            "choices": count(a != b),
            "modes": count(modes),
            "departures": count(depart),
            "to_car": count((a != CAR) & (b == CAR)),
            "from_car": count((a == CAR) & (b != CAR)),
        }
        report["days"].append(row)
        write(output, report)
        print(
            f"Day {test['day']} · {test['added_car_trips']:,} cars · {row['modes']:,} mode differences",
            flush=True,
        )
    if days:
        control.save(output / "control")
        w.save(output / "feedback")
    return report
