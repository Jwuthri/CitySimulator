"""Linked assignment of inbound riders, scheduled train slots and radial road demand."""

import heapq

import numpy as np
from numba import njit

from . import BUS_TEST, BUSES, GATES


def fleet(inbound, outbound, turn=4):
    """Minimum consists for full runs with terminal continuity. No depot moves."""
    available = [[], []]
    starts = [0, 0]
    for dep, arr, end in sorted(
        (r[0], r[-1], i) for i, runs in enumerate((inbound, outbound)) for r in runs
    ):
        if available[end] and available[end][0] <= dep:
            heapq.heappop(available[end])
        else:
            starts[end] += 1
        heapq.heappush(available[1 - end], arr + turn)
    return sum(starts)


@njit(cache=True, nogil=True)
def queues(times, arrivals, seats):
    """Minute arrivals join the tail. Carry passengers between consecutive gates."""
    n = arrivals.shape[1]
    prev = np.full(n, -100.0)
    idx = np.zeros(n, np.int64)
    wait = np.zeros(n)
    boarded = np.zeros(n)
    misses = np.zeros(n)
    peak = 0.0
    full = 0
    maximum_lag = 0.0
    for r in range(len(times)):
        load = 0.0
        lag = 0.0
        for i in range(n):
            # 3% alight per intermediate stop on the inbound outer section.
            load *= 0.97
            t = max(times[r, i] + lag, prev[i] + 1.35)
            room = seats - load
            got = 0.0
            while idx[i] < arrivals.shape[0] and idx[i] <= t and room > 1.0e-8:
                k = idx[i]
                people = min(room, arrivals[k, i])
                got += people
                room -= people
                wait[i] += people * (t - k)
                arrivals[k, i] -= people
                if arrivals[k, i] < 1.0e-8:
                    idx[i] += 1
            if idx[i] < arrivals.shape[0] and idx[i] <= t:
                misses[i] += arrivals[
                    idx[i] : min(int(t) + 1, arrivals.shape[0]), i
                ].sum()
            boarded[i] += got
            load += got
            peak = max(peak, load)
            if load >= seats - 1.0e-6:
                full += 1
            # Only the excess over the scheduled dwell budget is carried forward.
            prev[i] = t
            lag = t - times[r, i] + max(0.0, got * 0.13 - 16) / 60
            maximum_lag = max(maximum_lag, lag)
    return boarded, wait, misses, peak, full, maximum_lag


def rail_ops(s, entries, profiles, capacity):
    cols = s.labels[: s.labels.index("Jourdain") + 1]
    arrivals = np.zeros((600, len(cols)))
    for i, name in enumerate(cols):
        share = {"Porte des Lilas": 0.72, "Place des Fêtes": 0.7}.get(name, 1.0)
        curve = profiles.get(name, profiles["Mairie des Lilas"])
        # Service through 10:30 clears the queue from arrivals 06:00–10:00.
        arrivals[360:, i] = (
            np.repeat(curve[6:10], 60) * entries[name] * share * 0.87 / 60
        )
    demand = arrivals.sum(0)
    board, minutes, left, peak, full, lag = queues(
        s.stamps[s.stamps[:, 0] < 630], arrivals, capacity
    )
    delay = np.zeros(len(s.gates))
    for j, name in enumerate(cols):
        delay[s.gates.index(name)] = minutes[j] / max(1, board[j]) + 30 * arrivals[
            :, j
        ].sum() / max(1, demand[j])
    return delay, {
        "peak_load": peak,
        "capacity": capacity,
        "wait": minutes.sum() / max(1, board.sum()),
        "full_calls": full,
        "denials": left.sum(),
        "unserved": arrivals.sum(),
        "boarded": board.sum(),
        "arrivals": demand.sum(),
        "max_delay": lag,
    }


def access(s, agent, traffic, bus_delay, train_delay):
    walk = s.walk * agent["walk"]
    via = s.feeder + s.ride * traffic[:, None] + bus_delay[s.route] + agent["transfer"]
    # Smooth access-mode choice. Infeasible feeders have infinite time.
    board_prob = 1 / (1 + np.exp(np.clip((via - walk) / 2, -60, 60)))
    board_prob[s.route < 0] = 0
    minutes = np.minimum(walk, via) - 2 * np.log1p(np.exp(-np.abs(walk - via) / 2))
    return minutes + train_delay, board_prob


def assign(s, d, agent, state):
    minutes, prob = access(s, agent, *state)
    # Utilities are in minutes. One weighted group per residential cell and job hub.
    total = minutes[:, :, None] + s.cost[None, :, :]
    tau = agent["dispersion"]
    weights = np.exp(-total / tau)
    denom = weights.sum(axis=1)
    choice = weights / denom[:, None, :]
    cost = -tau * np.log(denom)
    return (
        (choice * d.shares[:, None, :]).sum(axis=2),
        (cost * d.shares).sum(axis=1),
        prob,
    )


def train_agent(s, d, agent, counts):
    # Leave one gate out of the demand scale fit. The tested gate stays in the network.
    choice, cost, _prob = assign(s, d, agent, zero(s, d))
    exposure = d.pop / (1 + np.exp(np.clip((cost - 46) / 6, -40, 40)))
    proxy = exposure @ choice
    observed = np.array([counts[k] for k in GATES])
    predictions = proxy * (observed.sum() - observed) / (proxy.sum() - proxy)
    error = np.abs(predictions - observed).sum() / observed.sum()
    return exposure * observed.sum() / exposure.sum(), float(error), predictions


def zero(s, d):
    return np.zeros(len(d.pop)), np.zeros(len(BUSES)), np.zeros(len(s.gates))


def roads(d, car, initial):
    # Four approach sectors, normalized to 2023 pressure. Most traffic is exogenous.
    group = d.groups
    after = np.bincount(group, weights=car, minlength=4)
    before = np.bincount(group, weights=initial, minlength=4)
    ratio = 1 + 0.35 * (after - before) / np.maximum(before, 1)
    delay = 0.15 * (ratio**4 - 1)
    return delay[group], (after - before).sum(), delay


def feeder_load(s, connections, reference, counts):
    penalty = np.zeros(len(BUSES))
    result = {}
    for j, name in enumerate(BUSES):
        if name not in s.service:
            continue
        trips = s.service[name]
        frequency = trips["peak"] / 4
        capacity = 80 * trips["runs"]
        # A loaded segment can carry other riders elsewhere on the line.
        if name in BUS_TEST:
            key = "Bus " + name
            base = counts[key]
            factor = trips["runs"] / reference["service"][name]["runs"]
            share = min(1, 0.7 * base / max(1, reference["connections"][j]))
            background = base - reference["connections"][j] * share
            value = background * factor**0.55 + connections[j] * share
            result[key] = value
        else:
            value = connections[j] + 0.3 * capacity
        peak_ratio = value * 0.13 * 0.65 / (max(1, frequency) * 80)
        penalty[j] = min(14, max(0, peak_ratio - 0.8) * 30 / max(1, frequency))
    return penalty, result
