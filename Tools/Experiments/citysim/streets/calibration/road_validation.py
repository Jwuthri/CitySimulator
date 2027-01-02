"""Passive travel-time probes, never used to adjust demand or road costs."""

import csv
import shutil
from datetime import date
from urllib.request import urlopen

import numpy as np

from ...activity.sources import DEPTS
from ...gtfs.census import digest
from ..routing import Router, roads
from ..traffic import read
from . import od, street_data
from .driver_choice import OUT, validate
from .fit import SEED

NOVEMBER = "https://static.data.gouv.fr/resources/trajets-realises-en-covoiturage-registre-de-preuve-de-covoiturage/f7d1fed2-f33d-41d0-8eb3-a0134b8e3267/20261206-200348/2026-11.csv"


def journeys(reader):
    seen = set()
    for x in reader:
        if x[8] not in DEPTS or x[18] not in DEPTS or x[1] in seen:
            continue
        if (
            not x[3].startswith("2026-11-")
            or date.fromisoformat(x[3]).weekday() >= 5
            or not "06" <= x[4][:2] < "11"
        ):
            continue
        try:
            lat, lon, lat2, lon2, minutes = map(float, (x[6], x[5], x[16], x[15], x[25]))
        except ValueError:
            continue
        if not (0 < minutes <= 240 and np.isfinite([lat, lon, lat2, lon2]).all()):
            continue
        seen.add(x[1])
        h, m, s = map(int, x[4].split(":"))
        yield lat, lon, lat2, lon2, h * 3600 + m * 60 + s, minutes, int("75" in (x[8], x[18]))


def probes(offline=False):
    path = OUT / "2026-11.csv"
    if not path.exists():
        if offline:
            raise FileNotFoundError(path)
        tmp = path.with_suffix(".part")
        with urlopen(NOVEMBER, timeout=180) as f, tmp.open("wb") as out:
            shutil.copyfileobj(f, out)
        tmp.replace(path)
    with path.open() as f:
        reader = csv.reader(f, delimiter=";")
        if next(reader)[25] != "journey_duration":
            raise ValueError("Unexpected RPC columns")
        data = np.array(list(journeys(reader)))
    rng = np.random.default_rng(SEED)
    sample = np.concatenate(
        [rng.permutation(np.flatnonzero(data[:, 6] == v))[:1500] for v in (0, 1)]
    )
    data = data[sample]
    r = roads()
    od.apply_links(r, read(od.FOLDER / "pool.npz").changes)
    c = read(street_data.FOLDER / "context.npz")
    r.bus[c.blocked] = r.lanes[c.blocked]
    router = Router(r, workers=2, movements=True)
    pairs, gap = router.snap(data[:, :4].reshape(-1, 2, 2))
    valid = (gap.max(1) < 250) & (pairs[:, 0] != pairs[:, 1])
    inside = c.inside[pairs].any(1)
    parts = []
    for local in (True, False):
        if not local:
            router.cost[c.zone] = 1e7
        ix = np.flatnonzero(valid & (inside == local))
        if not len(ix):
            continue
        z = router.route(pairs[ix])
        ok = z["ok"][z["row"]]
        row = z["row"][ok]
        lengths = np.diff(z["ptr"])[row]
        start = np.r_[0, lengths.cumsum()]
        at = np.repeat(z["ptr"][row] - start[:-1], lengths) + np.arange(start[-1])
        parts.append((ix[ok], lengths, z["path"][at]))
    ix, length, path_edges = map(np.concatenate, zip(*parts))
    ptr = np.r_[0, length.cumsum()]
    back = r.src[path_edges[:-1]] == r.dst[path_edges[1:]]
    back[ptr[1:-1] - 1] = False
    keep = ~np.logical_or.reduceat(np.r_[back, False], ptr[:-1])
    path_edges = path_edges[np.repeat(keep, length)]
    ptr = np.r_[0, length[keep].cumsum()]
    validate(r, c, path_edges, ptr)
    filtered = data[ix[keep]]
    np.savez(
        OUT / "probes.npz",
        path=path_edges,
        ptr=ptr,
        depart=filtered[:, 4].astype("i4"),
        minutes=filtered[:, 5],
        paris=filtered[:, 6].astype(bool),
        sample=len(sample),
        sha=digest(path),
        context=digest(street_data.FOLDER / "context.npz"),
    )
    print("Matched", len(filtered), "of", len(sample))
