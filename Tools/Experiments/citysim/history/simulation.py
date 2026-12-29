"""Use the existing household simulator with the same networks, seed and traffic response."""

from ..activity.population import simulate
from ..tours.destinations import candidates
from ..tours.households import family, reserve
from ..tours.simulate import adapt, audit, entries, seed_day
from ..tours.travel import Roads


def scenarios(p, nets, seed, vehicles=None):
    roads = Roads()
    members = {**p, **family(p, seed)}
    if vehicles:
        members["cars"] = vehicles(members, seed)
    members["slot"], denied = reserve(members)
    options = candidates(members, seed)
    base, free = seed_day(members, options, nets["train"], roads)
    for key, s in nets.items():
        day, travel = adapt(base, free, options, s, roads)
        yield key, day, travel, dict(audit(day), denied=denied)


def current(nets, weight, seed):
    p, stats, cells = simulate(weight, seed)
    demand = {}
    for key, day, travel, a in scenarios(p, nets, seed):
        demand[key] = entries(day, travel)
        stats[key] = a
    return cells, demand, stats
