"""Historical scenario branches, independent of the blinded extension score."""

from dataclasses import dataclass

import numpy as np

from ..activity import PURPOSES
from ..activity.population import SEED, WEIGHT
from ..line11.forecast import load
from ..tours.destinations import candidates
from ..tours.experiment import Scenario
from ..tours.households import family, reserve
from ..tours.simulate import adapt, audit, seed_day
from ..tours.travel import Roads
from . import REFERENCE
from .calibration import allocate, alternatives, balance
from .demand import reconstruct, vehicles
from .forecast import prepare
from .network import services


@dataclass
class Experiment:
    """One reconstructed population. Fit against the pre-extension day once."""

    networks: dict
    base: dict
    free: dict
    options: np.ndarray
    roads: Roads
    mass: np.ndarray
    parameters: tuple
    regions: list
    forecast: str

    @classmethod
    def build(cls, weight=WEIGHT, seed=SEED, folder=REFERENCE):
        if type(weight) is not int or weight < 1:
            raise ValueError("Invalid weight")
        run, sha = load(folder)
        params = tuple(run["calibration"]["parameters"])
        prepare()
        nets = services()
        people, _, _ = reconstruct(weight, seed)
        people.update(family(people, seed))
        people["cars"] = vehicles(people, seed)
        people["slot"], _ = reserve(people)
        options = candidates(people, seed)
        roads = Roads()
        base, free = seed_day(people, options, nets["train"], roads)
        day, _ = adapt(base, free, options, nets["train"], roads)
        audit(day)
        mass, regions = balance(day)
        return cls(nets, base, free, options, roads, mass, params, regions, sha)

    def branch(self, network="after", *, traffic=1.0, delays=(), iterations=2):
        """Return a synthetic weekday with calibrated trip and boarding weights."""
        if network not in self.networks:
            raise ValueError("Unknown network state")
        if type(iterations) is not int or iterations < 1:
            raise ValueError("Invalid iterations")
        s = self.networks[network]
        delay = np.zeros(s.hourly.shape)
        for gate, start, end, minutes in delays:
            if not (0 <= start < end <= 24 and np.isfinite(minutes) and minutes >= 0):
                raise ValueError("Invalid delay")
            delay[s.net.keys.index(gate), start:end] += minutes
        day, travel = adapt(
            self.base,
            self.free,
            self.options,
            s,
            self.roads,
            delay=delay,
            traffic=traffic,
            iterations=iterations,
        )
        opts = alternatives(day, travel, self.mass)
        # Changes to gate delays affect both timed itinerary choice and
        # the final probabilistic assignment of scheduled rail legs.
        gate = opts["cells"] // (24 * len(PURPOSES))
        opts["onward"] += delay[gate, opts["cells"] % 24]
        boardings = allocate(opts, *self.parameters).sum((1, 2))
        return Scenario(
            {**day, "mass": self.mass},
            audit(day),
            dict(zip(s.net.keys, boardings.tolist())),
        )
