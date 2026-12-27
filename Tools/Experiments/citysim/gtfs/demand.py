"""Link a deterministic sample of CitySim commuters to the regional timetable."""

import math
import random
from datetime import date, timedelta

from .importer import clock


def coordinates(tile):
    """Inverse of the Paris map compiler's local Mercator projection."""
    if not 0 <= tile < 512**2:
        raise ValueError("Expected a Paris tile")
    lat, lon = math.radians(48.859), math.radians(2.326)
    r = 40075016.6856 * math.cos(lat) / (2 * math.pi)
    north = math.asinh(math.tan(lat)) + (tile // 512 * 16 - 4088) / r
    return math.degrees(math.atan(math.sinh(north))), math.degrees(lon + (tile % 512 * 16 - 4088) / r)


def evaluate(network, commuters, day, *, sample=20, seed=1, closed_routes=(), radius=600):
    """Replay the same departure requests for every branch. Never count missing journeys as zero."""
    network._date(day)
    if sample < 1 or sample > len(commuters):
        raise ValueError("Sample must fit the exported population")
    requests = random.Random(seed).sample(commuters, sample)
    outcomes = []
    for c in requests:
        # Use the model's original commute estimate to choose a fixed departure time.
        offset, start = divmod(c["start"] - c["estimate"], 1440)
        local = (date.fromisoformat(day) + timedelta(days=offset)).isoformat()
        plan = network.journey(
            coordinates(c["home"]),
            coordinates(c["destination"]),
            local,
            clock(start * 60),
            closed_routes=closed_routes,
            radius=radius,
        )
        outcomes.append(
            {
                "id": c["id"],
                "home": c["home"],
                "destination": c["destination"],
                "day": local,
                "request": clock(start * 60),
                "budget_minutes": c["estimate"],
                "journey": plan,
            }
        )
    served = [r for r in outcomes if r["journey"]]
    return {
        "feed": network.meta["sha256"],
        "date": day,
        "sample": sample,
        "seed": seed,
        "closed_routes": list(closed_routes),
        "radius_m": radius,
        "served": len(served),
        "no_itinerary": sample - len(served),
        "on_time": sum(r["journey"]["seconds"] <= 60 * r["budget_minutes"] for r in served),
        "mean_minutes": sum(r["journey"]["seconds"] for r in served) / len(served) / 60
        if served
        else None,
        "outcomes": outcomes,
    }


def trip_loads(journeys, *, rider_weight=1, capacities=None):
    """Peak requested load per dated run. Optional route capacities are physical places.

    Sequence numbers distinguish repeated visits to the same platform. Alightings
    and boardings at one stop are netted before measuring the next segment.
    """
    from collections import Counter

    capacities = {} if capacities is None else capacities
    if any(type(v) is not int or v <= 0 for v in (rider_weight, *capacities.values())):
        raise ValueError("Supply positive integer rider weight and passenger capacities")
    runs = {}
    for journey in journeys:
        if not journey:
            continue
        for leg in journey["legs"]:
            key = leg["service"], leg["trip"], leg["route"]
            changes = runs.setdefault(key, Counter())
            changes[leg["board_sequence"]] += 1
            changes[leg["alight_sequence"]] -= 1
    loads = []
    for (day, trip, route), changes in sorted(runs.items()):
        current = peak = 0
        first_peak = None
        for seq in sorted(changes):
            current += changes[seq]
            if current > peak:
                peak, first_peak = current, seq
        load = peak * rider_weight
        places = capacities.get(route)
        loads.append(
            {
                "service": day,
                "trip": trip,
                "route": route,
                "peak_after_sequence": first_peak,
                "rider_weight": rider_weight,
                "peak_representatives": peak,
                "peak_passengers": load,
                "capacity": places,
                "whole_representatives": places // rider_weight if places else None,
                "peak_excess_passengers": max(0, load - places) if places else None,
            }
        )
    return loads
