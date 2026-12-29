"""Read INSEE 2015 population and living standards and the 2016 commute matrix."""

import csv
import io
import subprocess
import tempfile
from collections import Counter, defaultdict
from pathlib import Path
from zipfile import ZipFile

import numpy as np

from ..activity.population import locate, sample, validate
from ..activity.sources import DEPTS, coordinates, facilities
from ..benchmark.network import CENTER
from ..gtfs.census import project
from ..history.demand import TRIPS
from . import DATA


def grid():
    with tempfile.TemporaryDirectory() as tmp, ZipFile(DATA / "grid15.zip") as z:
        path = Path(tmp) / "grid.7z"
        path.write_bytes(z.read("Filosofi2015_carreaux_200m_csv.7z"))
        with subprocess.Popen(
            ["bsdtar", "-xOf", str(path), "Filosofi2015_carreaux_200m_metropole.csv"],
            stdout=subprocess.PIPE,
        ) as proc:
            lines = io.TextIOWrapper(proc.stdout, encoding="utf8")
            header = next(lines).strip().split(",")
            if [header[i] for i in [5, 8, 15, 27, 34]] != [
                "Depcom",
                "Ind",
                "Ind_snv",
                "Ind_6_10",
                "Ind_80p",
            ]:
                raise ValueError("Check 2015 grid fields")
            for line in lines:
                r = line.split(",", 6)
                zone = r[5][:5]
                if zone[:2] not in DEPTS:
                    continue
                north, east = map(int, r[0].split("mN")[1].split("E"))
                v = r[6].split(",")
                pop = float(v[2])
                if pop <= 0:
                    continue
                ages = np.array(v[21:29], float)
                yield (
                    east + 100,
                    north + 100,
                    zone,
                    pop,
                    [sum(ages[:2]), ages[2], sum(ages[3:6]), sum(ages[6:])],
                    float(v[9]) / pop / 12,
                    float(v[4]) / max(1, float(v[3])),
                    float(v[7]) / max(1, float(v[3])),
                )
        if proc.wait():
            raise ValueError("Failed reading population")


def residents(weight, seed):
    if type(weight) is not int or weight < 1:
        raise ValueError("Invalid sampling weight")
    east, north, zones, pop, ages, income, poverty, owners = map(np.array, zip(*grid()))
    points = coordinates(east, north, 3035)
    xy = project(points)
    rng = np.random.default_rng(seed)
    matrix = defaultdict(Counter)
    jobs = Counter()
    arrivals = Counter()
    propensity = TRIPS[:, -1] / TRIPS.sum(1)
    with (
        ZipFile(DATA / "flows16.zip") as z,
        io.TextIOWrapper(z.open(z.namelist()[0]), encoding="latin1") as stream,
    ):
        it = csv.reader(stream, delimiter=";")
        if next(it)[-1] != "NBFLUX_C16_ACTOCC15P":
            raise ValueError("Check commute vintage")
        for src, _, dst, _, v in it:
            if src[:2] not in DEPTS or dst[:2] not in DEPTS:
                continue
            matrix[src][dst] += float(v)
            jobs[dst] += float(v)
            arrivals[dst] += float(v) * propensity[DEPTS[src[:2]]]
    scale = (2220 / 5313) * sum(jobs.values()) / sum(arrivals.values())
    keep = (np.abs(xy - CENTER) < 33000).all(1)
    names, group = np.unique(zones[keep], return_inverse=True)
    split = 0.5 * (
        1 / np.bincount(group)[group]
        + pop[keep] / np.bincount(group, pop[keep]).clip(1)[group]
    )
    work = split * np.array([arrivals[z] * scale + 0.2 * jobs[z] for z in names])[group]
    home = pop[keep] * (0.4 + propensity[[DEPTS[z[:2]] for z in zones[keep]]] * scale)
    cells = np.column_stack((points[keep], home, work, pop[keep]))
    p, stats = sample(zones, ages, rng, weight)
    matched = locate(p, xy, zones, matrix, facilities(), rng)
    p["zone"] = zones[p["cell"]]
    validate(p)
    for k, values in [("income", income), ("poverty", poverty), ("owners", owners)]:
        p[k] = values[p["cell"]]
    stats.update(
        agents=len(p["mass"]),
        residents=float(p["mass"].sum()),
        flows=sum(map(len, matrix.values())),
        jobs=sum(jobs.values()),
        cells=len(pop),
        matched=matched,
        legs=len(p["mode"]),
        income=np.percentile(p["income"], [10, 50, 90]).tolist(),
    )
    return p, cells, stats
