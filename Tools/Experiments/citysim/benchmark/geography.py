"""Worker and resident weights for the inner region. No rail outcomes."""

import csv
import io
import shutil
import subprocess
import tempfile
from collections import Counter
from pathlib import Path
from zipfile import ZipFile

import numpy as np
from pyproj import Transformer

from ..gtfs.census import DATA, MOBILITY, digest
from ..line11 import ROOT as OLD
from . import ROOT


def cells(archive):
    # Use the same vintage and 200 m cells as the original Line 11 study,
    # extended to include both ends of 14 and the western RER E extension.
    project = Transformer.from_crs(4326, 3035, always_xy=True)
    x, y = project.transform(2.35, 48.855)
    with tempfile.TemporaryDirectory() as tmp, ZipFile(archive) as z:
        file = Path(tmp) / "cells.7z"
        with z.open("Filosofi2019_carreaux_200m_csv.7z") as src, file.open("wb") as dst:
            shutil.copyfileobj(src, dst)
        with subprocess.Popen(
            ["bsdtar", "-xOf", str(file), "carreaux_200m_met.csv"],
            stdout=subprocess.PIPE,
        ) as proc:
            for line in io.TextIOWrapper(proc.stdout):
                if not line.startswith("CRS3035RES200mN"):
                    continue
                north, east = map(int, line.split(",", 1)[0].split("mN")[1].split("E"))
                if abs(east - x) > 33000 or abs(north - y) > 33000:
                    continue
                fields = line.split(",", 7)
                yield (
                    east + 100,
                    north + 100,
                    fields[5].split()[0][:5],
                    float(fields[6]),
                )
        if proc.returncode:
            raise ValueError("Failed to read INSEE grid")


def workers(archive):
    resident, transit, jobs, arrivals = (Counter() for _ in range(4))
    with (
        ZipFile(archive) as z,
        io.TextIOWrapper(z.open("FD_MOBPRO_2022.csv"), encoding="utf-8-sig") as f,
    ):
        it = csv.reader(f, delimiter=";")
        header = next(it)
        h, a, j, w, m, reg, dest = [
            header.index(k)
            for k in ("COMMUNE", "ARM", "DCLT", "IPONDI", "TRANS", "REGION", "REGLT")
        ]
        for row in it:
            if row[reg] != "11" and row[dest] != "11":
                continue
            home = row[a] if row[h] == "75056" else row[h]
            weight = float(row[w])
            resident[home] += weight
            jobs[row[j]] += weight
            if row[m] == "6":
                transit[home] += weight
                arrivals[row[j]] += weight
    return resident, transit, jobs, arrivals


def population():
    cache = ROOT / "catchments.npz"
    grid = OLD / "raw/grid.zip"
    flows = DATA / MOBILITY
    sources = [digest(p) for p in (grid, flows, Path(__file__))]
    if cache.is_file():
        with np.load(cache, allow_pickle=False) as z:
            if z["sources"].tolist() == sources:
                return z["data"]
    east, north, zones, people = zip(*cells(grid))
    lon, lat = Transformer.from_crs(3035, 4326, always_xy=True).transform(east, north)
    residents, transit, jobs, arrivals = workers(flows)
    # Blend equal shares and residential weights within each municipality.
    size = Counter(zones)
    totals = Counter()
    for zone, p in zip(zones, people):
        totals[zone] += p
    home = []
    work = []
    for zone, p in zip(zones, people):
        share = 0.5 * (1 / size[zone] + p / max(1, totals[zone]))
        home.append(p * (0.4 + transit[zone] / max(1, residents[zone])))
        work.append(share * (arrivals[zone] + jobs[zone] * 0.2))
    data = np.column_stack([lat, lon, home, work, people])
    if len(data) < 5000 or not np.isfinite(data).all() or min(data[:, 2:].flat) < 0:
        raise ValueError("Invalid catchments")
    ROOT.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=ROOT, delete=False) as tmp:
        np.savez_compressed(tmp, sources=sources, data=data)
    Path(tmp.name).replace(cache)
    return data
