"""2019 population, job flows and survey days. No access to rail outcomes."""

import csv
import io
import shutil
import subprocess
import tempfile
from collections import Counter, defaultdict
from pathlib import Path
from zipfile import ZipFile

import numpy as np
from pyproj import Transformer

from ..gtfs.census import project
from . import archive

DEPTS = {"75": 0, "92": 1, "93": 1, "94": 1, "77": 2, "78": 2, "91": 2, "95": 2}


def read_grid():
    # INSEE counts per 200 m home cell. Exclude under-6s outside the EMP frame.
    with tempfile.TemporaryDirectory() as tmp, ZipFile(archive("grid.zip")) as z:
        file = Path(tmp) / "cells.7z"
        with z.open("Filosofi2019_carreaux_200m_csv.7z") as src, file.open("wb") as dst:
            shutil.copyfileobj(src, dst)
        with subprocess.Popen(
            ["bsdtar", "-xOf", str(file), "carreaux_200m_met.csv"],
            stdout=subprocess.PIPE,
        ) as proc:
            lines = io.TextIOWrapper(proc.stdout)
            header = next(lines).strip().split(",")
            assert header[25:34] == [
                "ind_6_10",
                "ind_11_17",
                "ind_18_24",
                "ind_25_39",
                "ind_40_54",
                "ind_55_64",
                "ind_65_79",
                "ind_80p",
                "ind_inc",
            ]
            for line in lines:
                fields = line.split(",", 6)
                zone = fields[5][:5]
                if zone[:2] not in DEPTS:
                    continue
                north, east = map(int, fields[0].split("mN")[1].split("E"))
                data = fields[6].split(",")
                ages = np.array(data[19:27], float)
                yield (
                    east + 100,
                    north + 100,
                    zone,
                    float(data[0]),
                    [sum(ages[:2]), ages[2], sum(ages[3:6]), sum(ages[6:])],
                )
        if proc.wait():
            raise ValueError("Cannot read INSEE grid")


def coordinates(east, north, crs):
    lon, lat = Transformer.from_crs(crs, 4326, always_xy=True).transform(east, north)
    return np.column_stack((lat, lon))


def flows():
    residents, transit, jobs, arrivals = [Counter() for _ in range(4)]
    matrix = defaultdict(Counter)
    with (
        ZipFile(archive("mob.zip")) as z,
        io.TextIOWrapper(z.open("FD_MOBPRO_2019.csv"), encoding="utf-8-sig") as f,
    ):
        header = next(f).strip().split(";")
        h, a, j, w, m, r, d = [
            header.index(k)
            for k in ("COMMUNE", "ARM", "DCLT", "IPONDI", "TRANS", "REGION", "REGLT")
        ]
        for line in f:
            row = line.split(";")
            if row[r] != "11" and row[d] != "11":
                continue
            home = row[a] if row[h] == "75056" else row[h]
            job = row[j]
            weight = float(row[w])
            residents[home] += weight
            jobs[job] += weight
            if row[m] == "6":
                transit[home] += weight
                arrivals[job] += weight
            if row[r] == row[d] == "11":
                matrix[home][job] += weight
    return matrix, residents, transit, jobs, arrivals


def geography():
    east, north, zones, people, ages = zip(*read_grid())
    latlon = coordinates(east, north, 3035)
    matrix, residents, transit, jobs, arrivals = flows()
    # Reconstruct the benchmark's 66 km square and its exact exposure formula.
    x, y = Transformer.from_crs(4326, 3035, always_xy=True).transform(2.35, 48.855)
    keep = (abs(np.array(east) - 100 - x) <= 33000) & (
        abs(np.array(north) - 100 - y) <= 33000
    )
    sizes = Counter()
    totals = Counter()
    for i in np.flatnonzero(keep):
        sizes[zones[i]] += 1
        totals[zones[i]] += people[i]
    home, work = [], []
    for i in np.flatnonzero(keep):
        zone, p = zones[i], people[i]
        share = 0.5 * (1 / sizes[zone] + p / max(1, totals[zone]))
        home.append(p * (0.4 + transit[zone] / max(1, residents[zone])))
        work.append(share * (arrivals[zone] + jobs[zone] * 0.2))
    cells = np.column_stack([latlon[keep], home, work, np.array(people)[keep]])
    return cells, project(latlon), np.array(zones), np.array(ages), matrix


def facilities():
    locations = []
    with (
        ZipFile(archive("bpe.zip")) as z,
        io.TextIOWrapper(z.open("bpe21_ensemble_xy.csv"), encoding="latin1") as f,
    ):
        it = csv.DictReader(f, delimiter=";")
        for r in it:
            if r["REG"] != "11":
                continue
            try:
                x, y = float(r["LAMBERT_X"]), float(r["LAMBERT_Y"])
            except ValueError:
                continue
            if not 500000 < x < 800000 or not 6700000 < y < 7000000:
                continue
            code = r["TYPEQU"]
            kind = {"B": 3, "C": 2, "D": 4, "E": 7, "F": 8, "G": 8}.get(code[0], 5)
            if code in ("A504", "C702"):
                kind = 9
            if code == "A501":
                kind = 4
            locations.append((x, y, kind, r["DEPCOM"]))
    x, y, kinds, zones = zip(*locations)
    return project(coordinates(x, y, 2154)), np.array(kinds), np.array(zones)


def purpose(code):
    if code == "7.3":
        return 9
    if code.startswith("1."):
        return {"1.1": 0, "1.2": 6, "1.3": 6, "1.4": 2, "1.5": 7}[code]
    return {"2": 3, "3": 4, "4": 5, "5": 6, "6": 7, "7": 8, "8": 5, "9": 1}[code[0]]


def mode(row):
    modes = {row[f"MMOY{i}S"] for i in range(1, 5)}
    if modes & {"5.7", "5.8", "5.9"}:
        return 4
    if any(m.startswith("5.") for m in modes):
        return 3
    if modes & {"2.1", "2.2"}:
        return 1
    if any(m.startswith(("2.", "3.", "4.")) for m in modes):
        return 2
    return 0 if row["MMOY1S"].startswith("1.") else 5


def minute(s):
    h, m, _ = map(int, s.split(":"))
    return h * 60 + m


def pattern(day):
    # Only complete single-day home tours. Keep every intermediate stop.
    day.sort(key=lambda d: int(d["num_dep"]))
    if (
        day[0]["MOTPREC"] != "1.1"
        or day[-1]["MMOTIFDES"] != "1.1"
        or int(day[0]["nb_dep"]) != len(day)
    ):
        return
    last = 0
    legs = []
    for d in day:
        if d["mobloc"] != "1" or d["REG_DES"] != "Ile-de-France":
            return
        dep, arr = minute(d["MORIHDEP"]), minute(d["MDESHARR"])
        if dep < last or arr <= dep or arr >= 1440:
            return
        last = arr
        code = d["MMOTIFDES"]
        legs.append(
            (
                dep,
                arr,
                purpose(code),
                mode(d),
                float(d["MDISTTOT_fin"]) * 1000,
                code == "9.1",
                code in ("6.1", "6.3"),
            )
        )
    return float(day[0]["POND_JOUR"]), legs


def inactivity(person):
    if person["MIMMOSEM"] == "1":
        return 1.0
    # Reconstruct which 5 of the 7 flags refer to weekdays.
    days = ["lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi", "dimanche"]
    visit = days.index(person["MDATE_jour"]) + int(person["MDATE_delai"])
    return (
        sum(
            int(person["IMMODEP_" + c])
            for i, c in enumerate("ABCDEFG", 1)
            if (visit - i) % 7 < 5
        )
        / 5
    )


def diaries():
    with ZipFile(archive("emp.zip")) as z:

        def table(key, sep=";"):
            path = next(p for p in z.namelist() if key in p)
            with io.TextIOWrapper(z.open(path), encoding="latin1") as f:
                yield from csv.DictReader(f, delimiter=sep)

        dept = {r["ident_men"]: r["DEP_RES"] for r in table("tcm_men", ",")}
        ages = {r["ident_ind"]: int(r["AGE"]) for r in table("tcm_ind_kish")}
        group = {}
        inactive = defaultdict(list)
        for r in table("k_indiv"):
            d = dept[r["IDENT_MEN"]]
            if d not in DEPTS:
                continue
            key = r["IDENT_IND"]
            cell = (
                DEPTS[d],
                int(np.searchsorted([18, 25, 65], ages[key], side="right")),
            )
            group[key] = cell
            if r["IMMODEP_FLAG"] == "1":
                inactive[cell].append((inactivity(r), float(r["pond_indC"])))
        days = defaultdict(list)
        for r in table("deploc", ","):
            if r["IDENT_IND"] in group and r["TYPEJOUR"] == "1":
                days[r["IDENT_IND"]].append(r)
    patterns = defaultdict(list)
    for key, day in days.items():
        p = pattern(day)
        if p:
            patterns[group[key]].append(p)
    rates = {
        k: np.average(np.array(v)[:, 0], weights=np.array(v)[:, 1])
        for k, v in inactive.items()
    }
    return (
        patterns,
        rates,
        {
            "respondents": len(group),
            "weekdays": len(days),
            "complete": sum(map(len, patterns.values())),
            "inactivity": sum(map(len, inactive.values())),
        },
    )
