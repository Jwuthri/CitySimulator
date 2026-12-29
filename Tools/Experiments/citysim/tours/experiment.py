"""In-memory scenario API. Counterfactuals never edit a locked study."""

from dataclasses import dataclass

import numpy as np

from ..activity.population import SEED, WEIGHT, simulate
from .destinations import candidates
from .forecast import prepare
from .households import family, reserve
from .network import services
from .simulate import adapt, audit, changes, entries, seed_day
from .travel import Roads


@dataclass
class Scenario:
    day: dict
    audit: dict
    boardings: dict

    def compare(self, other):
        if self.day["home"] is not other.day["home"]:
            raise ValueError("Use scenarios from the same population")
        return changes(self.day, other.day)


@dataclass
class Experiment:
    base: dict
    free: dict
    options: np.ndarray
    networks: dict
    roads: Roads

    @classmethod
    def build(cls, weight=WEIGHT, seed=SEED):
        prepare()
        p, _, _ = simulate(weight, seed)
        p.update(family(p, seed))
        p["slot"], _ = reserve(p)
        options = candidates(p, seed)
        nets = services()
        roads = Roads()
        base, free = seed_day(p, options, nets["train"], roads)
        return cls(base, free, options, nets, roads)

    def branch(self, network="spring", *, traffic=1.0, delays=(), iterations=2):
        """Each gate delay is (key, first hour, exclusive last hour, minutes)."""
        if network not in self.networks:
            raise ValueError("Unknown network state")
        if not isinstance(iterations, int) or iterations < 1:
            raise ValueError("Use at least one iteration")
        service = self.networks[network]
        delay = np.zeros_like(service.hourly)
        for gate, start, end, minutes in delays:
            if not (0 <= start < end <= 24 and minutes >= 0 and np.isfinite(minutes)):
                raise ValueError("Invalid delay")
            delay[service.net.keys.index(gate), start:end] += minutes
        day, travel = adapt(
            self.base,
            self.free,
            self.options,
            service,
            self.roads,
            delay=delay,
            traffic=traffic,
            iterations=iterations,
        )
        count = entries(day, travel).sum((1, 2))
        return Scenario(day, audit(day), dict(zip(service.net.keys, count.tolist())))
