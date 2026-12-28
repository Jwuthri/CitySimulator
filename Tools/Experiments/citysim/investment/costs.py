"""Incremental public cost benchmarks, in whole constant 2025 euros."""

from math import ceil

from .volumes import annual

YEARS = 5
LIMIT = 500_000_000
TOP_UP = 152_000_000
CPI = {2017: 83.68, 2020: 86.59, 2021: 88.01, 2022: 92.61, 2024: 99.07}
SOURCES = {
    "index": [
        "INSEE · purchasing power",
        "Series 011813530, 2025 = 100. General inflation proxy, not a construction index.",
        "https://www.insee.fr/en/statistiques/serie/011813530",
    ],
    "bus": [
        "Mulhouse Alsace Agglomération · 2021",
        "€350k standard / €520k articulated biogas bus incl. tax. Assume 20% VAT removed for comparison. Procurement proxy outside Paris.",
        "https://www.m2a.fr/wp-content/uploads/2021/10/2021-05-Mobilites-DP-Lancement-BUS-BIOGAZ.pdf#page=7",
    ],
    "bes": [
        "Île-de-France Mobilités · Bus Entre Seine",
        "€120.2M dedicated lanes including land, €200k annual upkeep and €6.50 per bus-km. July 2020 investment basis also assumed for operating rates.",
        "https://www.iledefrance-mobilites.fr/medias/portail-idfm-projets/c951edef-3ddf-4402-aa0e-2cf896024173_F.pdf",
    ],
    "length": [
        "Bus Entre Seine · scope",
        "8.2 km of dedicated bus lanes. Excludes €4.8M of accompanying works.",
        "https://www.iledefrance-mobilites.fr/le-reseau/projets/bus-entre-seine/en-chiffres",
    ],
    "train": [
        "Île-de-France Mobilités · Regio 2N",
        "€589M for the 42-unit R deployment. Use 2017 announcement year as price basis.",
        "https://www.iledefrance-mobilites.fr/actualites/decouvrez-regio-2n-nouveau-train-de-grande-couronne/",
    ],
    "railop": [
        "Trans-Missions · regional trains",
        "2022 TER proxy per train-km, €1.04 energy and €3.94 maintenance. Excludes train paths, crew and capital.",
        "https://www.trans-missions.eu/quels-couts-dexploitation-pour-les-futurs-serm/",
    ],
    "tram": [
        "Île-de-France Mobilités · T1 order",
        "28 TW20 trams for €88.62M in current euros, treated as 2024. Proxy across tram types.",
        "https://www.iledefrance-mobilites.fr/medias/portail-idfm/Zn0R95bWFbowe7qq_RAA_158-1.pdf#page=76",
    ],
    "tramop": [
        "Île-de-France Mobilités · T1 operations",
        "Projected €7.57M per 797,000 annual tram-km, January 2017.",
        "https://www.iledefrance-mobilites.fr/medias/portail-idfm-projets/410bbe27-d0cb-4544-a64a-6213398b0ac1_T1NR_Schema_Principe-3.pdf#page=58",
    ],
}


def euros(value, year):
    return value * 100 / CPI[year]


def price(p, days):
    """Gross procurement + incremental service, no credit for displaced stock."""
    mode, kind = p["mode"], p["kind"]
    v = annual(days, kind)
    km, fleet = v["km"], v["fleet"]
    if km <= 0 or fleet <= 0:
        raise ValueError(f"No scheduled activity for {p['id']}")
    units = fleet
    basis = km
    if mode == "bus" and kind == "priority":
        units = basis = v["corridor"]
        unit = "km of bus lanes"
        capital = euros(120_200_000 / 8.2, 2020)
        operating = euros(200_000 / 8.2, 2020)
        sources = ["bes", "length"]
    elif mode == "bus" and kind in ("frequency", "capacity"):
        larger = kind == "capacity" or p["route"] == "IDFM:C01248"
        unit = "articulated buses" if larger else "standard buses"
        capital = euros((520_000 if larger else 350_000) / 1.2, 2021)
        # Same crew and timetable for upsizing. Only variable running costs rise.
        operating = euros(6.50, 2020) * (0.15 if kind == "capacity" else 1)
        sources = ["bus", "bes"]
    elif p["route"] == "IDFM:C01731" and kind == "capacity":
        units = ceil(42 * 0.25)
        unit = "Regio 2N equivalents"
        capital = euros(589_000_000 / 42, 2017)
        operating = euros(1.04 + 3.94, 2022) * 0.25
        sources = ["train", "railop"]
    elif mode == "tram" and kind in ("frequency", "capacity"):
        # T2 normally runs coupled pairs. Use T1 order prices per single unit.
        count = 2 if p["route"] == "IDFM:C01390" else 1
        units = ceil(fleet * count * (0.25 if kind == "capacity" else 1))
        unit = "tram equivalents"
        capital = euros(88_620_000 / 28, 2024)
        operating = euros(7_570_000 / 797_000, 2017) * (
            0.075 if kind == "capacity" else 1
        )
        sources = ["tram", "tramop"]
    else:
        raise ValueError("No cost benchmark for " + p["id"])
    capex = round(units * capital)
    opex = round(basis * operating)
    return dict(
        p,
        units=units,
        unit=unit,
        basis=basis,
        capital_rate=capital,
        operating_rate=operating,
        sources=sources,
        capex=capex,
        opex=opex,
        cost=capex + YEARS * opex,
        high=ceil((120 * capex + 115 * YEARS * opex) / 100),
    )


def totals(library, ids):
    return {
        k: sum(library[i][k] for i in ids) for k in ("capex", "opex", "cost", "high")
    }
