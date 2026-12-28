"""Paired service-day experiments over a shared, immutable regional timetable."""

import json
from datetime import date, timedelta
from pathlib import Path
from types import SimpleNamespace

import numpy as np

from ..gtfs import HOME
from ..gtfs.assignment import connections
from ..gtfs.census import digest
from ..gtfs.choices import WALK
from ..rail.engine import RailLab
from ..rail.sites import networks
from . import BUDGET, DATA
from .catalog import LIMITS, budget_of, catalog
from .preparation import prepare_stops, skeleton
from .timetable import board, booking, compile_bank


def scenarios(day, seed, repeats=8):
    d = date.fromisoformat(day)
    friday = (d + timedelta(days=(4 - d.weekday()) % 7)).isoformat()
    weekend = (d + timedelta(days=(5 - d.weekday()) % 7)).isoformat()

    def case(
        key,
        label,
        service,
        draw,
        growth=0,
        rain=0,
        buffer=0,
        loss=0,
        share=1,
        hold=False,
        shuffle=False,
    ):
        return {
            "id": key,
            "label": label,
            "date": service,
            "seed": draw,
            "growth": growth,
            "rain": rain,
            "buffer": buffer,
            "loss": loss,
            "share": share,
            "hold": hold,
            "shuffle": shuffle,
        }

    tests = [
        case("base", "Weekday", day, seed),
        case("growth", "Suburban growth", day, seed + 1, growth=12),
        case("rain", "Rainy Friday", friday, seed + 2, rain=15, buffer=30),
        case("sat", "Saturday", weekend, seed + 3, share=0.45, hold=True),
    ]
    rng = np.random.default_rng(seed + 107)
    for j in range(repeats):
        wet = bool(rng.integers(2))
        tests.append(
            case(
                f"draw{j}",
                f"Stress {j + 1}",
                friday if wet else day,
                seed + 999 + j,
                growth=int(rng.integers(1, 21)),
                rain=15 if wet else 0,
                buffer=30 if wet else 0,
                loss=int(rng.integers(5, 21)),
                hold=True,
                shuffle=True,
            )
        )
    return tests


def draws(case, homes, pm_ids):
    # Sample commuter clusters so that a return trip stays with its AM traveller.
    rng = np.random.default_rng(case["seed"])
    copies = np.ones(len(homes), "i4")
    if case["share"] < 1:
        copies = (rng.random(len(homes)) < case["share"]).astype("i4")
    elif case["shuffle"]:
        copies = rng.poisson(1, len(homes)).astype("i4")
    if case["growth"]:
        copies += (homes // 1000 != 75) & (
            rng.random(len(homes)) < case["growth"] / 100
        )
    return [
        np.repeat(np.arange(len(x), dtype="i4"), x) for x in (copies, copies[pm_ids])
    ]


def itinerary(base, delta=None):
    start = base["ptr"][:-1].copy()
    end = base["ptr"][1:].copy()
    legs = base["legs"]
    walk = base["walk"].copy()
    if delta:
        ids = delta["ids"]
        start[ids] = len(legs) + delta["ptr"][:-1]
        end[ids] = len(legs) + delta["ptr"][1:]
        walk[ids] = delta["walk"]
        legs = np.vstack([legs, delta["legs"]])
    return {"start": start, "end": end, "legs": legs, "walk": walk}


def raw_results(arrays, depart):
    arr, wait, miss, denied, load = arrays
    return np.column_stack(
        (np.where(arr >= 0, arr - depart, -1), wait, miss, denied, load)
    ).astype("i4")


class Model:
    def __init__(
        self, n, folder=DATA, workers=4, log=print, limits=LIMITS, include_stations=True
    ):
        self.n = n
        self.folder = Path(folder)
        self.log = log
        log("Loading regional schedules and both commute windows")
        lab = RailLab(n)
        self.plans = lab.plans
        self.day = self.plans[0].meta["day"]
        self.weight = self.plans[0].meta["weight"]
        self.cap = lab.cap
        self.rail = np.array([r["mode"] in ("rer", "train", "metro") for r in n.routes])
        self.tracks = lab.atlas.tracks
        source = HOME / "streets/impact/people.npz"
        am, pm = self.plans
        if pm.meta["demand"]["morning"] != digest(source):
            raise ValueError("Return cohort does not match street branch")
        with np.load(source, allow_pickle=False) as z:
            self.pm_ids = np.flatnonzero((z["choice"] < WALK) & (z["after"] >= 0))
        if not np.array_equal(
            am.requests[self.pm_ids, :4], pm.requests[:, [1, 0, 3, 2]]
        ):
            raise ValueError("Return cohort mismatch")
        proposals, changed = (
            prepare_stops(lab, self.folder, workers, log)
            if include_stations
            else ([], {})
        )
        log("Locating repeated boarding failures and designing projects")
        self.projects = catalog(n, self.plans, proposals, limits)
        self.library = {p["id"]: p for p in self.projects}
        self.include_stations = include_stations
        self.templates = []
        for j, p in enumerate(self.plans):
            base = skeleton(n, p.graph, p.offsets, p.legs, p.arrivals)
            self.templates.append(
                {
                    None: itinerary(base),
                    **{k: itinerary(base, v[j]) for k, v in changed.items()},
                }
            )
        self.banks = {}
        self.base_book = {}
        self.identity = {
            "source": n.meta["sha256"],
            "plans": [p.meta["plan_hash"] for p in self.plans],
            "day": self.day,
            "weight": self.weight,
        }
        self.names = json.loads((HOME / "demand/zones.json").read_text())

    def prepare(self, case):
        key = (case["date"], case["rain"])
        if key in self.banks:
            if (key, 0, case["buffer"]) not in self.base_book:
                self._book(key, case)
            return
        self.log(f"Compiling {case['date']} · {case['label']}")
        if key[0] == self.day:
            plans, tracks = self.plans, self.tracks
        else:
            plans = [
                SimpleNamespace(graph=connections(self.n, {**p.meta, "day": key[0]}))
                for p in self.plans
            ]
            tracks = networks(self.n, plans)[0] if self.include_stations else []
        self.banks[key] = [
            compile_bank(self.n, p, self.projects, tracks, j, key[1])
            for j, p in enumerate(plans)
        ]
        self._book(key, case)

    def _book(self, key, case):
        for j, p in enumerate(self.plans):
            bank = self.banks[key][j]
            self.base_book[key, j, case["buffer"]] = booking(
                bank,
                self.templates[j][None],
                p.requests[:, 4],
                np.zeros(len(self.projects) + 1, bool),
                p.meta["horizon"] * 60,
                case["buffer"],
            )

    def sample(self, case):
        return draws(case, self.plans[0].requests[:, 0], self.pm_ids)

    def evaluate(self, ids, case, sample, budget=BUDGET):
        budget_of(ids, self.library, budget)
        key = (case["date"], case["rain"])
        cap = self.cap.copy()
        station = None
        lines = []
        chosen = np.zeros(len(self.projects) + 1, bool)
        for i, item in enumerate(self.projects, 1):
            if item["id"] not in ids:
                continue
            if item["kind"] == "capacity":
                line = self.n.route_key[item["route"]]
                cap[line] = round(cap[line] * (1.5 if item["mode"] == "bus" else 1.25))
            else:
                chosen[i] = True
                lines.append(self.n.route_key[item["route"]])
                if item["kind"] == "station":
                    station = item["id"]
        cap[self.rail] = np.maximum(
            self.weight, np.floor(cap[self.rail] * (1 - case["loss"] / 100))
        )
        states = []
        for j, p in enumerate(self.plans):
            bank = self.banks[key][j]
            depart = p.requests[:, 4]
            info = self.base_book[key, j, case["buffer"]]
            if chosen.any():
                info = booking(
                    bank,
                    self.templates[j][station],
                    depart,
                    chosen,
                    p.meta["horizon"] * 60,
                    case["buffer"],
                    info,
                    lines,
                )
            outcome = board(
                bank, info, cap, self.weight, p.meta["grace"] * 60, depart, sample[j]
            )
            states.append(raw_results(outcome, depart[sample[j]]))
        return states
