"""One round trip per modeled tour. Carry any parked vehicle back to its origin."""

from dataclasses import dataclass

import numpy as np

from ..tours.households import tours
from .streets import paths


def pairs(day):
    a, b, _ = tours(day)
    person = day["person"][a]
    keep = (
        (b == a + 1)
        & (day["age"][person] > 0)
        & (day["joint"][person] < 0)
        & (day["purpose"][a] != 7)
    )
    return a[keep], b[keep]


def departures(bus, homes, minute):
    d, stop = bus.tree.query(homes, k=3)
    walk = d * 1.25 / 72
    time = minute[:, None] * 60
    seek = stop.astype("i8") * 200000 + time + walk * 60
    idx = np.searchsorted(bus.departures, seek)[:, :, None] + np.arange(14)
    idx = idx.clip(max=len(bus.departures) - 1)
    depart = bus.departures[idx] - stop[:, :, None] * 200000
    valid = (
        (depart >= time[:, :, None] + walk[:, :, None] * 60)
        & (depart < time[:, :, None] + (walk[:, :, None] + 20) * 60)
        & (d[:, :, None] <= 480)
    )
    mins = (bus.arrival[idx] - time[:, :, None]) / 60

    def flat(x):
        return x.reshape(len(homes), -1)

    return (
        flat(bus.gate[idx]),
        flat(np.where(valid, mins, np.inf)),
        flat(bus.route[idx]),
    )


def feeder_options(buses, homes, out, back):
    # A household needs a usable scheduled journey in both directions.
    gate, duration, route = departures(buses[0], homes, out)
    home_gate, return_time, _ = departures(buses[1], homes, 1800 - back)
    row = np.arange(len(out))
    options = []
    for _ in range(4):
        k = duration.argmin(1)
        i = gate[row, k]
        ret = np.where(home_gate == i[:, None], return_time, np.inf).min(1)
        options.append((i, duration[row, k], ret, route[row, k]))
        duration[gate == i[:, None]] = np.inf
    return [np.column_stack(col) for col in zip(*options)]


@dataclass
class Routes:
    first: np.ndarray
    last: np.ndarray
    out_hour: np.ndarray
    back_hour: np.ndarray
    minutes: np.ndarray
    mode: np.ndarray
    route: np.ndarray


def calculate(day, catch, buses, nets, state):
    a, b = pairs(day)
    largest = nets["after"].net
    lookup = {}
    for key, s in nets.items():
        ids = {k: i for i, k in enumerate(s.net.keys)}
        lookup[key] = np.array([ids.get(k, -1) for k in largest.keys])
    results = {k: [] for k in ["access", "feeder", "prior"]}
    for pos in range(0, len(a), 4000):
        ii, jj = a[pos : pos + 4000], b[pos : pos + 4000]
        who = day["person"][ii]
        home = day["home"][who]
        gates, walk, drive = paths(catch, home)
        dest, egress, _ = paths(catch, day["destination"][ii])
        ids = egress.argsort(1)[:, :4]
        dest = np.take_along_axis(dest, ids, axis=1)
        egress = np.take_along_axis(egress, ids, axis=1)
        leave = day["depart"][ii]
        finish = day["arrive"][jj]
        return_start = day["depart"][jj]
        # Allow a 20 min shift within each day, without overlapping another tour.
        after = np.where(
            (jj + 1 < day["offsets"][who + 1]),
            day["depart"][np.minimum(jj + 1, len(day["depart"]) - 1)],
            1440,
        )
        latest = np.minimum(finish + 20, after - 1)
        offer = feeder_options(buses, home, leave, latest)
        # Ownership is unobserved. Give a deterministic subset a bicycle, keeping
        # observed riders eligible. A driver needs a reserved car for both legs.
        bike = ((day["mode"][ii] == 1) | ((who.astype("i8") * 2654435761 % 100) < 30))[
            :, None
        ]
        car = ((day["slot"][ii] >= 0) & (day["slot"][jj] == day["slot"][ii]))[:, None]
        times = np.stack(
            [
                np.where(walk <= 1900, walk / 74, np.inf),
                np.where(bike & (walk <= 5000), walk / 215 + 4, np.inf),
                np.where(car & (drive <= 8000), drive / 360 + 8, np.inf),
            ]
        )
        active = times.min(0)
        access = np.column_stack((active, offer[1]))
        returning = np.column_stack((active, offer[2]))
        kinds = np.column_stack((times.argmin(0), np.full_like(offer[0], 3)))
        line = np.column_stack((np.full_like(gates, -1), offer[3]))
        gates = np.column_stack((gates, offer[0]))
        exit_walk = np.where(egress <= 1800, egress / 74, np.inf)
        h1 = ((leave[:, None] + np.minimum(access, 90)) // 60).astype(int) % 24
        h2 = ((return_start[:, None] + np.minimum(exit_walk, 90)) // 60).astype(
            int
        ) % 24
        x = np.arange(len(who))
        for name, s in nets.items():
            if name not in (state, "before" if state == "after" else "no8"):
                continue
            f = lookup[name][gates]
            t = lookup[name][dest]
            out = s.hourly[f, h1]
            back = s.hourly[t, h2]
            # Wait proxy includes directional uncertainty. Do not use an
            # unavailable station, a zero-service hour, or an identical gate.
            one = access + np.clip(60 / np.maximum(1, out), 1, 25)
            two = exit_walk + np.clip(60 / np.maximum(1, back), 1, 25)
            u, v = f[:, :, None], t[:, None, :]
            forward = one[:, :, None] + s.minutes[u, v] + exit_walk[:, None, :]
            reverse = two[:, None, :] + s.minutes[v, u] + returning[:, :, None]
            valid = (
                (u >= 0)
                & (v >= 0)
                & (u != v)
                & (out[:, :, None] > 0)
                & (back[:, None, :] > 0)
            )
            valid &= (
                forward
                <= (np.minimum(return_start - 5, day["arrive"][ii] + 20) - leave)[
                    :, None, None
                ]
            ) & (reverse <= (latest - return_start)[:, None, None])
            cost = np.where(valid, (forward + reverse) * 0.5, np.inf)
            best = cost.argmin(2)
            values = cost.min(2)
            for result in ["access", "feeder"] if name == state else ["prior"]:
                subset = values[:, :7] if result == "access" else values
                i = subset.argmin(1)
                j = best[x, i]
                results[result].append(
                    (
                        gates[x, i],
                        dest[x, j],
                        h1[x, i],
                        h2[x, j],
                        values[x, i],
                        kinds[x, i],
                        line[x, i],
                    )
                )
    return {
        k: Routes(*(np.concatenate(x) for x in zip(*rows)))
        for k, rows in results.items()
    }
