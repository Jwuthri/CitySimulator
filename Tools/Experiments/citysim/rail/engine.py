"""Evaluate counterfactual stops without changing the regional source graph."""

from types import SimpleNamespace

import numpy as np

from ..gtfs import HOME
from ..gtfs.assignment import Plans, access_links, scan
from ..gtfs.capacity import capacities
from ..gtfs.census import project
from ..gtfs.replay import index, replay
from .sites import ACCESS, TRANSFER, Atlas

PENALTY = 4 * 3600


def insert(g, pairs, station, seconds):
    """Split a running segment. Carry braking, dwell and acceleration
    to all subsequent calls on that trip. Keep original pickup/dropoff bits."""
    if not 20 <= seconds <= 300 or not pairs:
        raise ValueError("Choose 20–300 seconds of added time and at least one trip")
    rows, frac = map(np.asarray, zip(*pairs))
    rows = rows.astype("i4")
    before = g[rows]
    trip = before[:, 4]
    if (
        len(np.unique(trip)) != len(rows)
        or not np.all((frac > 0) & (frac < 1))
        or np.any(before[:, 1] <= before[:, 0])
    ):
        raise ValueError("Use one interior location per moving run")
    # GTFS may include the previous day's calls with negative run indices.
    origin = int(g[:, 4].min())
    boundary = np.full(int(g[:, 4].max()) - origin + 1, np.iinfo("i4").max, "i4")
    boundary[trip - origin] = before[:, 7]
    later = g[:, 7] > boundary[g[:, 4] - origin]
    branch = np.empty((len(g) + len(rows), 8), dtype=g.dtype)
    branch[: len(g)] = g
    branch[: len(g), :2] += later[:, None] * seconds
    branch[len(g) :] = before
    branch[:, 7] *= 2
    right = branch[len(g) :]
    right[:, 7] += 1
    brake = seconds // 4
    arrival = (
        before[:, 0]
        + np.rint((before[:, 1] - before[:, 0]) * frac).astype("i4")
        + brake
    )
    branch[rows, 1] = arrival
    branch[rows, 3] = station
    branch[rows, 6] &= 1
    right[:, 0] = arrival + seconds - 2 * brake
    right[:, 1] += seconds
    right[:, 2] = station
    right[:, 6] &= 2
    return branch[np.argsort(branch[:, 0], kind="stable")], later


def extend(ptr, table, sources, targets, cost, size):
    """Append walk links to an existing CSR table, keeping row order stable."""
    lengths = np.diff(ptr)
    counts = np.bincount(sources, minlength=size)
    ends = (np.pad(lengths, (0, size - len(lengths))) + counts).cumsum()
    out = np.empty((len(table) + len(sources), 2), dtype="i4")
    extra = ends[sources] - counts[sources]
    order = np.argsort(sources, kind="stable")
    start = np.repeat(counts.cumsum() - counts, counts)
    extra[order] += np.arange(len(order)) - start
    orig = np.ones(len(out), bool)
    orig[extra] = False
    out[orig] = table
    out[extra, 0] = targets
    out[extra, 1] = cost
    return np.r_[0, ends].astype("i4"), out


def access(base, walking, platforms, station):
    wi, w, li, links = base
    ix = np.flatnonzero(walking <= ACCESS)
    walk = extend(wi, w, ix, station, np.ceil(walking[ix] / 1.25) + 90, len(wi) - 1)
    stops = np.flatnonzero(platforms <= TRANSFER)
    cost = np.ceil(platforms[stops] / 1.25) + 120
    others = np.full(len(stops), station, dtype="i4")
    transfer = extend(
        li,
        links,
        np.r_[stops, others, station],
        np.r_[others, stops, station],
        np.r_[cost, cost, 120],
        station + 1,
    )
    return (*walk, *transfer)


def elapsed(arrival, depart):
    # Keep failed journeys in paired comparisons.
    return np.where(arrival >= 0, arrival - depart, PENALTY)


def touched(p, neighbors, later, rows):
    """Baseline itinerary uses a modified service or an interchange in reach."""
    g = p.graph
    use = later.copy()
    use[rows] = True
    use |= neighbors[g[:, 2]] | neighbors[g[:, 3]]
    a, b = p.legs[:, :2].T
    # Mark a boarding/alighting on a changed trip or near the site.
    hit = use[a] | use[b]
    return np.flatnonzero(np.diff(np.r_[0, hit.cumsum()][p.offsets]) > 0)


def summarize(x, p, trial, station):
    g, offsets, legs, scheduled, result = trial
    arrival, wait, miss, refused, pressure, _, _load, _ = result
    a, b = legs[:, :2].T
    uses = (g[a, 2] == station) | (g[b, 3] == station)
    users = np.diff(np.r_[0, uses.cumsum()][offsets]) > 0
    diff = elapsed(x[0], p.requests[:, 4]) - elapsed(arrival, p.requests[:, 4])
    weight = p.meta["weight"]

    def count(mask):
        return int(np.count_nonzero(mask)) * weight

    return (
        {
            "requests": len(arrival) * weight,
            "planned_users": count(users),
            "hours": float(diff.sum()) * weight / 3600,
            "faster": count(diff > 0),
            "slower": count(diff < 0),
            "saved_5": count(diff >= 300),
            "lost_5": count(diff <= -300),
            "gained_access": count((x[0] < 0) & (arrival >= 0)),
            "lost_access": count((x[0] >= 0) & (arrival < 0)),
            "wait_hours": float((x[1] - wait).sum()) * weight / 3600,
            "missed": [count(v > 0) for v in (x[2], miss)],
            "denied": [count(v > 0) for v in (x[3], refused)],
            "crowded": [count(v >= 900) for v in (x[4], pressure)],
            "calls": int((g[:, 2] == station).sum()),
            "scheduled_hours": float(
                (
                    elapsed(p.arrivals, p.requests[:, 4])
                    - elapsed(scheduled, p.requests[:, 4])
                ).sum()
            )
            * weight
            / 3600,
        },
        diff,
        users,
    )


class RailLab:
    def __init__(self, n, seconds=60):
        self.n = n
        self.seconds = seconds
        self.plans = [
            Plans.load(n, f) for f in (HOME / "morning.npz", HOME / "day/evening.npz")
        ]
        am, pm = self.plans
        if (
            not np.array_equal(am.points, pm.points)
            or any(am.meta[k] != pm.meta[k] for k in ("day", "weight", "radius"))
            or am.meta["radius"] != ACCESS
            or am.meta["closed"]
            or pm.meta["closed"]
        ):
            raise ValueError(
                "Rebuild both commute windows using the same standard feed and walk radius"
            )
        self.net = SimpleNamespace(stops=range(len(n.stops) + 1), _trips=n._trips)
        self.station = len(n.stops)
        self.cap = capacities(n, {})
        self.access = access_links(n, am.points, ACCESS)
        self.atlas = Atlas(n, self.plans)
        self.baselines = []

    def _board(self, g, p, ptr, legs, arrivals):
        ix = index(self.n if g is p.graph else self.net, g)
        return replay(
            g,
            *ix,
            self.cap,
            p.meta["weight"],
            p.meta["grace"] * 60,
            legs,
            ptr[:-1],
            ptr[1:],
            p.requests[:, 4],
            arrivals,
        )

    def baseline(self):
        if not self.baselines:
            for p in self.plans:
                self.baselines.append(
                    self._board(p.graph, p, p.offsets, p.legs, p.arrivals)[:5]
                )

    def experiment(self, site, peak):
        xy = project([site["lat"], site["lon"]])
        track = self.atlas.tracks[site["track"]]
        pairs = track.crossings(peak, xy)
        p = self.plans[peak]
        g, later = insert(p.graph, pairs, self.station, self.seconds)
        walk = np.linalg.norm(self.atlas.points - xy, axis=1)
        dist = np.linalg.norm(self.atlas.stops - xy, axis=1)
        dist[~self.n._boarding] = np.inf
        more = access(self.access, walk, dist, self.station)
        return g, more, walk, dist, later, [k for k, _ in pairs]

    def screen(self, site, sample, seed):
        """Stratified, timetable-only screening. Full-network validation
        removes the catchment restriction and adds vehicle capacity."""
        total = 0.0
        var = 0.0
        checked = 0
        scope = 0
        for peak, p in enumerate(self.plans):
            g, more, walk, dist, later, rows = self.experiment(site, peak)
            direct = (walk[p.requests[:, 2]] <= ACCESS) | (
                walk[p.requests[:, 3]] <= ACCESS
            )
            affected = touched(p, dist <= TRANSFER, later, rows)
            groups = [np.flatnonzero(direct), affected[~direct[affected]]]
            rng = np.random.default_rng(seed + peak)
            ids = []
            factors = []
            for group in groups:
                if not len(group):
                    continue
                size = min(sample // 2, len(group))
                ids.append(rng.choice(group, size, replace=False))
                factors.append(len(group))
            if not ids:
                continue
            who = np.concatenate(ids)
            q = p.requests[who]
            _, _, arr = scan(g, q, more, p.meta["horizon"], 1)
            change = elapsed(p.arrivals[who], q[:, 4]) - elapsed(arr, q[:, 4])
            pos = 0
            for cohort, n in zip(ids, factors):
                m = len(cohort)
                gain = change[pos : pos + m] * p.meta["weight"] / 3600
                pos += m
                total += gain.mean() * n
                if m < n:
                    var += gain.var(ddof=1) * n * (n - m) / m
                checked += m
                scope += n
        return {
            "hours": round(float(total), 3),
            "se": round(float(np.sqrt(var)), 3),
            "sample": checked,
            "scope": scope,
        }

    def validate(self, site, workers=4):
        self.baseline()
        metrics = []
        pairs = []
        for peak, p in enumerate(self.plans):
            g, more, *_ = self.experiment(site, peak)
            ptr, legs, arr = scan(g, p.requests, more, p.meta["horizon"], workers)
            result = self._board(g, p, ptr, legs, arr)
            m, changes, users = summarize(
                self.baselines[peak], p, (g, ptr, legs, arr, result), self.station
            )
            metrics.append(m)
            pairs.append(
                {
                    "seconds": changes,
                    "users": users,
                    "before": self.baselines[peak][0],
                    "after": result[0],
                    "home": p.requests[:, peak],
                    "work": p.requests[:, 1 - peak],
                }
            )
            del g, legs, result
        return metrics, pairs
