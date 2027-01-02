"""Matched evaluation of full journeys. Publish only simulated values to the player."""

import json
from types import SimpleNamespace

import numpy as np

from ...gtfs.census import digest
from ..queues import BINS, assign
from ..traffic import read
from . import (
    corridor_fit,
    driver_choice,
    network_fit,
    od,
    operations,
    road_validation,
    street_data,
)
from .driver_choice import OUT
from .fit import SEED, Samples, jam_features, probabilities
from .street_data import FOLDER


def append(d, z):
    offset = len(d.ptr) - 1
    d.ptr = np.r_[d.ptr, len(d.path) + z.ptr[1:]]
    d.path = np.r_[d.path, z.path]
    return np.arange(offset, len(d.ptr) - 1, dtype="i4")


def alternatives(d, ids, times, choices):
    # Substitute a single matched representative, never both routes.
    match = {(int(row), int(t)): i for i, (row, t) in enumerate(zip(ids, times, strict=True))}
    replacement = append(d, choices)
    adjusted = ids.copy()
    parked = np.zeros(len(ids), bool)
    for new, old, depart, garage in zip(
        replacement, d.row[choices.original], choices.depart, choices.parked, strict=True
    ):
        j = match.pop((int(old), int(depart)), None)
        if j is not None:
            adjusted[j] = new
            parked[j] = garage
    print("Replaced", int(sum(adjusted != ids)), "garage", int(sum(parked)), flush=True)
    return adjusted, parked


def passage(r, d, ids, times, edges, city, weight, capacity):
    lookup = np.full(len(r.src), -1, dtype="i4")
    lookup[edges] = np.arange(len(edges))
    count = np.r_[0, np.cumsum(lookup[d.path] >= 0, dtype="i4")]
    ptr = np.r_[0, np.diff(count[d.ptr])[ids].cumsum()]
    del count
    visits = np.empty(ptr[-1], dtype="i4")
    clock = np.empty_like(visits)
    trace = lookup, ptr[:-1].copy(), visits, clock
    assign(r, d, ids, times, weight, capacity=capacity, trace=trace)
    if not np.array_equal(trace[1], ptr[1:]):
        raise ValueError("Incomplete passages")
    z = SimpleNamespace(visits=visits, clock=clock, ids=ids, ptr=ptr)
    return network_fit.matrix(z, city)


def replay(wide=False):
    r, d, cfg, items, t, city, ids, times, source = operations.model()
    choice_file = OUT / ("wide_choices.npz" if wide else "choices.npz")
    choices = read(choice_file)
    probes = read(OUT / "probes.npz")
    control = read(FOLDER / "spatial.npz")
    base = read(network_fit.WORK / "spatial.npz")
    prev = read(od.FOLDER / "spatial.npz")
    estimate = read(OUT / "prior.npz")
    if (
        str(choices.trace) != digest(FOLDER / "trace.npz")
        or str(estimate.trace) != str(choices.trace)
        or str(estimate.choices) != digest(OUT / "choices.npz")
        or str(probes.context) != digest(FOLDER / "context.npz")
    ):
        raise ValueError("Rebuild alternatives and probes for this network")
    weight = cfg["paths"]["weight"]
    capacity = cfg["params"]["capacity"]
    s = Samples(items)
    changed, parked = alternatives(d, ids, times, choices)
    passengers = append(d, probes)
    a = passage(r, d, changed, times, t.edges, city, weight, capacity)

    def score(name, vehicles, depart, garage_count=0, changes=0):
        cross = np.zeros((len(r.src), BINS), dtype="i4")
        duration, arrivals, area = assign(
            r,
            d,
            np.r_[vehicles, passengers],
            np.r_[depart, probes.depart],
            weight,
            capacity=capacity,
            active=len(vehicles),
            crossings=cross,
        )
        y = s.aggregate(cross)
        if name == "control":
            np.testing.assert_array_equal(y, control.pred[0])
        wait = s.aggregate(area) / (2 * s.span)
        lit = r.control[s.edge] == 1
        rate = r.rate[s.edge] * capacity * np.where(lit, 0.5, 1.0)
        features = jam_features(y / s.span, wait, rate, lit, s.h)
        prob, _ = probabilities(features, s.labels, s.train & s.city)
        trip = duration[len(vehicles) :] / 60
        # Cumulative arrivals less departures on every measured approach.
        queued = (arrivals[t.edges] - cross[t.edges]).cumsum(axis=1)
        hourly = cross[t.edges, 4:14].reshape(-1, 5, 2).sum(2)
        delay = area[t.edges, 4:14].reshape(-1, 5, 2).mean(2)
        np.savez(
            OUT / (name + ".npz"),
            pred=np.array([y, wait, prob]),
            edges=t.edges,
            flow=hourly,
            delay=delay,
            queues=queued[:, 5:14:2],
            trip=trip,
            vehicles=len(vehicles) * weight,
            parked=garage_count,
            changes=changes,
            ids=vehicles,
            depart=depart,
            choices=digest(choice_file),
            probes=digest(OUT / "probes.npz"),
        )
        print(
            name,
            "vehicles",
            len(vehicles) * weight,
            "travel error minutes",
            abs(trip - probes.minutes).mean(),
            flush=True,
        )

    if not wide:
        score("control", control.ids, control.depart)
    for name, model in [
        ("drivers", read(FOLDER / "prior.npz")),
        ("corridors", estimate),
        ("feedback", read(FOLDER / "prior.npz")),
    ]:
        if wide:
            if name != "drivers":
                continue
            name = "wide"
        y = operations.target(base, prev, model, items)
        if name == "feedback":
            # One bounded update for the difference between the target and
            # actual simulated discharges. Observed volumes never enter it.
            earlier = read(OUT / "drivers.npz")
            if str(earlier.choices) != digest(OUT / "choices.npz"):
                raise ValueError("Stale driver model")
            use = np.isin(base.edges, estimate.edges[~estimate.ring])
            shifts = (
                y[use]
                - earlier.flow[np.searchsorted(earlier.edges, base.edges[use]), base.hours[use] - 6]
            )
            y[use] += np.clip(shifts, -0.30 * y[use], 0.30 * y[use])
        chosen = operations.adjust(a, y, source >= len(prev.ids), weight)
        # Respect garage capacity even when the allocator clones a trip.
        first = np.r_[True, np.diff(chosen) != 0]
        vehicle = np.where(first | ~parked[chosen], changed[chosen], ids[chosen])
        offsets = np.random.default_rng(SEED).integers(-120, 121, len(chosen), dtype="i4")
        offsets[first] = 0
        score(
            name,
            vehicle,
            times[chosen] + offsets,
            int(parked[chosen[first]].sum()),
            int(sum(vehicle != ids[chosen])),
        )


def export_forecast(items, model, path):
    from csv import writer

    sites = {x["site"]: x["edge"] for x in items if x["department"] == "75"}
    if len(sites) != len({(x["site"], x["edge"]) for x in items if x["department"] == "75"}):
        raise ValueError("Counter moved between roads")
    with path.open("w", newline="") as f:
        w = writer(f)
        w.writerow(["arc", "hour", "vehicles", "delay_seconds"])
        for name, edge in sorted(sites.items()):
            i = np.searchsorted(model.edges, edge)
            if model.edges[i] != edge:
                raise ValueError("Unmatched player arc")
            for j in range(5):
                w.writerow(
                    [
                        int(name[1:]),
                        6 + j,
                        int(model.flow[i, j]),
                        round(float(model.delay[i, j]), 4),
                    ]
                )
    return len(sites)


def verify_dates(items, offline):
    import gzip
    from collections import defaultdict
    from urllib.request import urlopen

    from .diagnosis import DAYS, WEDNESDAYS, paris_url, urban

    days = ("2026-11-26", "2026-12-10")
    for day in days:
        if day in (*DAYS, *WEDNESDAYS, *network_fit.PRIOR, *network_fit.LATER):
            raise ValueError("Duplicate evaluation date")
        path = OUT / (day + ".json.gz")
        if not path.exists():
            if offline:
                raise FileNotFoundError(path)
            with urlopen(paris_url(day, False), timeout=90) as f:
                raw = f.read()
            if raw.startswith(b"\x1f\x8b"):
                raw = gzip.decompress(raw)
            if not json.loads(raw):
                raise ValueError("Missing day")
            path.write_bytes(gzip.compress(raw, mtime=0))
    meta = {x["site"]: x for x in items if x["reserved"] and urban(x)}
    groups = defaultdict(list)
    for x in network_fit.readings(items, days, OUT):
        if x["reserved"] and x["site"] in meta:
            groups[x["site"]].append(x)
    if {x["day"] for rows in groups.values() for x in rows} != set(days):
        raise ValueError("Incomplete days")
    return [{"id": k, "edge": meta[k]["edge"], "rows": v} for k, v in groups.items()]


def score_period(sites, model, junctions):
    from collections import defaultdict

    from scipy.stats import spearmanr

    samples = []
    inbound = defaultdict(list)
    for site in sites:
        i = np.searchsorted(model.edges, site["edge"])
        if model.edges[i] != site["edge"]:
            raise ValueError("Missing validation edge")
        for x in site["rows"]:
            j = x["start"] - 6
            q = model.flow[i, j]
            y = x["observed"]
            samples.append(
                (y, q, x["jam"], model.delay[i, j], model.queues[i, j], bool(site.get("outside")))
            )
            if site["id"] in junctions:
                inbound[junctions[site["id"]], x["day"], j].append((site["edge"], y, q))
    y, q, jam, delay, count, alias = np.asarray(samples).T
    # Combine two or more distinct monitored arms only. These are partial
    # approaches and cannot establish a complete turning matrix.
    groups = [
        np.sum(row, 0)[1:] for row in inbound.values() if len({x[0] for x in row}) == len(row) >= 2
    ]

    def error(y, q):
        return float(abs(y - q).sum() / y.sum()) if y.sum() > 0 else None

    return {
        "observations": len(y),
        "sites": len(sites),
        "wape": error(y, q),
        "unique_check": error(y[alias == 0], q[alias == 0]) if alias.any() else None,
        "approaches": len(groups),
        "approach_error": error(*np.array(groups).T) if groups else None,
        "jam_delay_rank": float(spearmanr(delay, jam).statistic)
        if np.ptp(delay) and np.ptp(jam)
        else None,
        "queued": float(count.mean()),
        "jam_fraction": float(jam.mean()),
    }


def report(offline=False, wide=True):
    import gzip

    from ..routing import roads
    from . import DATA, accuracy, diagnosis
    from .network_fit import OUTPUT

    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
    ix = {(x["edge"], x["start"]): j for j, x in enumerate(items)}
    probes = read(OUT / "probes.npz")
    matches = json.loads((OUT / "matches.json").read_text())
    by_edge = {x["edge"]: x for x in matches}
    junctions = {
        "P" + x["iu_ac"]: x["iu_nd_aval"]
        for x in street_data.records("road")
        if x["iu_nd_aval"] is not None
    }
    base = json.loads((FOLDER / "report.json").read_text())
    periods = {
        k: [s for s in v["sites"] if diagnosis.urban(s)] for k, v in base["operations"].items()
    }
    periods["wednesday"] = json.loads((diagnosis.CHECK / "wednesday.json").read_text())
    periods["thursday"] = verify_dates(items, offline)
    scores = {}
    journeys = {}
    selected = "drivers"
    for name in ["control", selected, "corridors", "feedback"] + (["wide"] if wide else []):
        z = read(OUT / (name + ".npz"))
        if str(z.probes) != digest(OUT / "probes.npz") or str(z.choices) != digest(
            OUT / ("wide_choices.npz" if name == "wide" else "choices.npz")
        ):
            raise ValueError("Stale replay")
        scores[name] = {k: score_period(sites, z, junctions) for k, sites in periods.items()}
        journeys[name] = {}
        for k, mask in [
            ("combined", np.ones(len(z.trip), bool)),
            ("paris", probes.paris),
            ("other", ~probes.paris),
        ]:
            y = probes.minutes[mask]
            q = z.trip[mask]
            journeys[name][k] = {
                "n": len(y),
                "minutes": float(y.mean()),
                "simulated": float(q.mean()),
                "mae": float(abs(y - q).mean()),
            }
        print(name, [round(v["wape"] * 100, 3) for v in scores[name].values()])
    model = read(OUT / (selected + ".npz"))
    arcs = export_forecast(items, model, OUT / "morning.csv")
    summary = {
        "scores": scores,
        "journeys": journeys,
        "arcs": arcs,
        "selected": selected,
        "changes": int(model.changes),
        "parked": int(model.parked),
        "direction": sum(x["direction_conflict"] for x in matches),
        "roads": len(matches),
        "inputs": {
            p.name: digest(p)
            for p in (
                OUT / "garages.json",
                OUT / "2026-11.csv",
                OUT / "2026-11-26.json.gz",
                OUT / "2026-12-10.json.gz",
                OUT / "morning.csv",
                FOLDER / "spatial.npz",
            )
        },
    }
    r = roads()
    base["drivers"] = {}
    for key, previous in base["operations"].items():
        sites = previous["sites"]
        for s in sites:
            e = s["edge"]
            s["audit"] = by_edge.get(e)
            for row in s["rows"]:
                j = ix[e, row["start"]]
                row.update(baseline=row["local"], local=float(model.pred[0, j]))
                if s["department"] == "75":
                    row.update(
                        baseline_risk=row["local_risk"],
                        local_risk=float(model.pred[2, j]),
                        queue_risk=float(model.pred[2, j]),
                        delay=float(model.pred[1, j]),
                    )
        data = network_fit.metrics(sites, r)
        urban = [s for s in sites if diagnosis.urban(s)]
        data["urban"] = accuracy.summarize([x for s in urban for x in s["rows"]])
        data["intervals"]["Other Paris streets"] = accuracy.interval(urban, r)
        data.update(
            mode="spatial",
            period=previous["period"],
            vehicles=int(model.vehicles),
            movement=True,
            drivers=True,
            omitted=previous["omitted"],
        )
        if abs(data["urban"]["local"]["wape"] - scores[selected][key]["wape"]) > 1e-9:
            raise ValueError("Player and dashboard disagree")
        base["drivers"][key] = data
        print(key, data["urban"], data["intervals"]["Other Paris streets"])
    summary["intervals"] = {
        k: v["intervals"]["Other Paris streets"] for k, v in base["drivers"].items()
    }
    (OUT / "summary.json").write_text(json.dumps(summary, indent=2, allow_nan=False))
    # Keep the earlier dashboard, including its stage audit, accessible.
    original = diagnosis.evaluate(offline, render_dashboard=False)
    original.update(drivers=base["drivers"], mobility=summary)
    accuracy.render(
        OUTPUT, json.dumps(original, ensure_ascii=False, allow_nan=False, separators=(",", ":"))
    )


def run(offline=False):
    driver_choice.generate(offline)
    road_validation.probes(offline)
    corridor_fit.prepare()
    corridor_fit.fit()
    replay()
    driver_choice.generate(offline, True)
    replay(True)
    report(offline)
