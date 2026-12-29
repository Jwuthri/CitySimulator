"""2010 residents, EGT travel controls, and 2011 workplace destinations."""

import csv
import io
from collections import Counter, defaultdict
from zipfile import ZipFile

import numpy as np
from pyproj import Transformer
from scipy.spatial import cKDTree

from ..activity.population import locate, sample, validate
from ..activity.sources import DEPTS, coordinates, facilities, read_grid
from ..gtfs.census import project
from . import DATA

# OMNIL EGT 2010, pp. 2–3 and 14. Weekday trips by residence, thousands.
SURVEY = "https://www.omnil.fr/medias/omnil/4aea1404-a1f1-444c-9a65-2215e725e506_-4.pdf"
POPULATION = np.array([2024, 3894, 4556]) * 1000
CARS = np.array([[0.554, 0.403, 0.043], [0.291, 0.524, 0.185], [0.127, 0.470, 0.403]])
# Walk, cycle, private motor + other mechanized, public transport.
TRIPS = (
    np.array(
        [
            [4390, 253, 840 + 174 + 67, 2694],
            [6083, 197, 4818 + 232 + 56, 3224],
            [5159, 196, 9733 + 163 + 45, 2354],
        ]
    )
    * 1000
)


def workplaces():
    matrix = defaultdict(Counter)
    jobs = Counter()
    arrivals = Counter()
    # Use the origin's all-purpose transit propensity scaled to the
    # regional EGT commute share. The OD file itself has no mode field.
    share = TRIPS[:, -1] / TRIPS.sum(1)
    with (
        ZipFile(DATA / "commuters.zip") as z,
        io.TextIOWrapper(z.open(z.namelist()[0]), encoding="latin1") as stream,
    ):
        rows = csv.reader(stream, delimiter=";")
        if next(rows)[-1] != "NBFLUX_C11_ACTOCC15P":
            raise ValueError("Wrong census vintage")
        for home, _, job, _, count in rows:
            if home[:2] not in DEPTS or job[:2] not in DEPTS:
                continue
            workers = float(count)
            matrix[home][job] += workers
            jobs[job] += workers
            arrivals[job] += workers * share[DEPTS[home[:2]]]
    scale = (2220 / 5313) * sum(jobs.values()) / sum(arrivals.values())
    return matrix, jobs, arrivals, share, scale


def cells_2010():
    # The DBF identifies 200 m cells, but no communes. Assign each to the
    # nearest known IDF cell, retaining 2010 headcounts even on changed land.
    east, north, zones, people, ages = zip(*read_grid())
    reference = np.column_stack((east, north))
    with (
        ZipFile(DATA / "cells.zip") as z,
        z.open("200m-carreaux-metropole/car_m.dbf") as f,
    ):
        header = f.read(193)
        if header[8:12] != bytes([193, 0, 109, 0]) or header[128:133] != b"ind_c":
            raise ValueError("Unknown 2010 grid layout")
        dtype = np.dtype(
            {
                "names": ["x", "y", "people"],
                "formats": ["S7", "S7", "S16"],
                "offsets": [45, 37, 77],
                "itemsize": 109,
            }
        )
        data = np.frombuffer(
            f.read(), dtype=dtype, count=int.from_bytes(header[4:8], "little")
        )
    xy = np.column_stack([data[k].astype("i4") for k in ("x", "y")]) + 100
    close = ((xy >= reference.min(0) - 600) & (xy <= reference.max(0) + 600)).all(1)
    distance, idx = cKDTree(reference).query(xy[close])
    valid = distance <= 600
    grid = xy[close][valid]
    residents = data["people"][close][valid].astype(float)
    keys, group = np.unique(zones, return_inverse=True)
    totals = np.bincount(group, people)
    ratios = np.column_stack(
        [np.bincount(group, a) / np.maximum(1, totals) for a in np.array(ages).T]
    )
    group = group[idx[valid]]
    age = residents[:, None] * ratios[group]
    zones = keys[group]
    rings = np.array([DEPTS[z[:2]] for z in zones])
    for r, n in enumerate(POPULATION):
        age[rings == r] *= n / age[rings == r].sum()
    return grid, zones, rings, residents, age, int((distance[valid] > 0).sum())


def reconstruct(weight, seed):
    rng = np.random.default_rng(seed)
    grid, zones, rings, pop, ages, imputed = cells_2010()
    latlon = coordinates(*grid.T, 3035)
    matrix, jobs, arrivals, share, scale = workplaces()
    origin = Transformer.from_crs(4326, 3035, always_xy=True).transform(2.35, 48.855)
    keep = (abs(grid - 100 - origin) <= 33000).all(1)
    # Same 66 km footprint and residential/employment accessibility formula
    # as the previous household model.
    names, group = np.unique(zones[keep], return_inverse=True)
    split = 0.5 * (
        1 / np.bincount(group)[group]
        + pop[keep] / np.bincount(group, pop[keep]).clip(1)[group]
    )
    work = split * np.array([arrivals[z] * scale + 0.2 * jobs[z] for z in names])[group]
    home = pop[keep] * (0.4 + share[rings[keep]] * scale)
    cells = np.column_stack([latlon[keep], home, work, pop[keep]])
    p, stats = sample(zones, ages, rng, weight)
    sites = facilities()
    matched = locate(p, project(latlon), zones, matrix, sites, rng)
    p["zone"] = zones[p["cell"]]
    validate(p)
    stats.update(
        agents=len(p["mass"]),
        legs=len(p["person"]),
        cells=len(grid),
        nearest=imputed,
        residents=float(pop.sum()),
        population=POPULATION.tolist(),
        communes=len(set(zones)),
        flows=sum(map(len, matrix.values())),
        jobs=sum(jobs.values()),
        matched=matched,
        workers=len(np.unique(p["person"][p["fixed"]])),
        transit=(share * scale).tolist(),
    )
    return p, stats, cells


def vehicles(p, seed):
    """Retain the ordering of car propensity from EMP; break ties randomly."""
    rng = np.random.default_rng(seed)
    head = p["household"]
    eligible = (head == np.arange(len(head))) & (p["age"] != 0)
    cars = np.zeros(len(head), dtype="i1")
    for r, rates in enumerate(CARS):
        ids = np.flatnonzero(eligible & (p["region"] == r))
        order = ids[np.argsort(p["cars"][ids] + rng.random(len(ids)))]
        cars[order] = np.searchsorted(
            rates.cumsum(), (np.arange(len(ids)) + 0.5) / len(ids)
        )
    return cars[head]
