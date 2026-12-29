"""Reusable in-memory economic and service branches, excluding ticket data."""

import json
from dataclasses import dataclass

import numpy as np

from ..activity import SHARED, SOURCES, archive
from ..activity.population import SEED, WEIGHT
from ..gtfs import compile_feed
from ..gtfs.census import digest
from ..history.simulation import scenarios
from ..line11.inputs import fetch
from ..streets import importer
from ..tours.simulate import entries
from . import DATA, TRAIN
from .choice import assign, fixed
from .economy import BASE, panel
from .latent import opportunities
from .network import networks
from .population import residents
from .routing import calculate, pairs
from .streets import build


def prepare():
    files = {}
    for key in ("grid15.zip", "flows16.zip", "emp.zip", "bpe.zip", "paris-2023.zip"):
        dest, url = (
            (DATA / key, TRAIN[key]) if key in TRAIN else (archive(key), SOURCES[key])
        )
        files[key] = {"url": url, "sha256": fetch(dest, url)}
    cache = SHARED / "network"
    if not cache.exists():
        compile_feed(archive("paris-2023.zip"), cache)
    if (
        json.loads((cache / "manifest.json").read_text())["sha256"]
        != files["paris-2023.zip"]["sha256"]
    ):
        raise ValueError("Timetable mismatch")
    roads = importer.ROOT / "roads.npz"
    if not roads.exists():
        importer.compile_roads(importer.fetch())
    files["roads.npz"] = {"url": importer.URL, "sha256": digest(roads)}
    return files


@dataclass
class Plan:
    day: dict
    raw: np.ndarray
    audit: dict
    paths: dict
    extra: tuple
    retained: np.ndarray

    @classmethod
    def create(cls, day, raw, audit, paths, extra, travel):
        return cls(day, raw, audit, paths, extra, fixed(day, travel, pairs(day)))


@dataclass
class Experiment:
    services: dict
    bus: object
    spaces: np.ndarray
    cells: np.ndarray
    stats: dict
    plans: dict
    sources: dict

    @classmethod
    def build(cls, weight=WEIGHT, seed=SEED):
        sources = prepare()
        nets, buses = networks()
        catch = build(nets["after"].net)
        p, cells, stats = residents(weight, seed)
        plans = {}
        for key, day, travel, audit in scenarios(
            p, {"train": nets["before"], "after": nets["after"]}, seed
        ):
            state = "before" if key == "train" else "after"
            if state == "before":
                extra = opportunities(day, seed)
            routes = calculate(day, catch, buses, nets, state)
            latent_paths = calculate(extra, catch, buses, nets, state)
            plans[state] = Plan.create(
                day, entries(day, travel), audit, routes, (extra, latent_paths), travel
            )
        return cls(nets, buses[0], catch.spaces, cells, stats, plans, sources)

    def branch(
        self,
        state="after",
        *,
        feed=True,
        induced=True,
        prices=None,
        exposure=0,
        elasticity=0.65,
    ):
        if state not in self.plans:
            raise ValueError("Unknown network")
        if induced and not feed:
            raise ValueError("The optional outing plan requires the feeder network")
        plan = self.plans[state]
        economy = None
        if prices is not None:
            baseline = panel()
            if isinstance(prices, int):
                prices = panel(BASE / f"economy{prices}.json")["values"]
            economy = (baseline, prices)
        return assign(
            plan.day,
            pairs(plan.day),
            plan.paths,
            self.services[state].net,
            self.services["after"].net,
            self.bus,
            self.spaces,
            plan.retained,
            feed=feed,
            extra=plan.extra if induced else None,
            economy=economy,
            exposure=exposure,
            elasticity=elasticity,
        )
