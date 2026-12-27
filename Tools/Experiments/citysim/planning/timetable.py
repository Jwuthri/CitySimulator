"""Compile timetable variants once. Activate projects at boarding time."""

from collections import defaultdict
from types import SimpleNamespace

import numpy as np
from numba import njit

from ..gtfs.census import project
from ..gtfs.replay import index, replay
from ..rail.engine import insert
from .preparation import group


def run_blocks(g, rows):
    if not len(rows):
        return []
    ordered = rows[np.lexsort((g[rows, 7], g[rows, 4]))]
    return np.split(ordered, np.flatnonzero(np.diff(g[ordered, 4])) + 1)


def services(g, rows, shift):
    """Place one extra run in alternating gaps on identical peak patterns."""
    families = defaultdict(list)
    for block in run_blocks(g, rows):
        if len(block) < 2:
            continue
        t = g[block[0], 0]
        if 6 * 3600 <= t < 10 * 3600 or 16 * 3600 <= t < 20 * 3600:
            families[g[block, 2:4].tobytes()].append(block)
    additions = []
    for trips in families.values():
        trips.sort(key=lambda t: g[t[0], 0])
        for a, b in zip(trips[::2], trips[1::2]):
            gap = g[b[0], 0] - g[a[0], 0]
            if 120 <= gap <= 1800:
                extra = g[a].copy()
                extra[:, :2] += gap // 2
                extra[:, 4] += shift
                additions.append(extra)
    return np.vstack(additions) if additions else g[:0]


@njit(cache=True)
def stretch(g, order, percent):
    # Preserve every original dwell and carry all running time changes forward.
    lag = 0
    for j in range(len(order)):
        k = order[j]
        if j == 0 or g[k, 4] != g[order[j - 1], 4]:
            lag = 0
        duration = g[k, 1] - g[k, 0]
        change = (
            max(1 - duration, round(duration * percent / 100)) if duration > 0 else 0
        )
        g[k, 0] += lag
        lag += change
        g[k, 1] += lag


def compile_bank(n, plan, projects, tracks, peak, rain=0):
    g = plan.graph
    if rain:
        g = g.copy()
        bus = np.array([r["mode"] == "bus" for r in n.routes])
        rows = np.flatnonzero(bus[g[:, 5]])
        stretch(g, rows[np.lexsort((g[rows, 7], g[rows, 4]))], rain)
    codes = np.zeros(len(g), "i2")
    sets = [g]
    tags = [codes]
    counts = {}
    stride = 4 * len(n._trips)
    for i, p in enumerate(projects, 1):
        kind = p["kind"]
        if kind == "capacity":
            continue
        r = n.route_key[p["route"]]
        rows = np.flatnonzero(g[:, 5] == r)
        if kind == "frequency":
            extra = services(g, rows, stride)
        elif kind == "priority":
            extra = g[rows].copy()
            stretch(extra, np.lexsort((extra[:, 7], extra[:, 4])), -12)
            codes[rows] = -i
            extra[:, 4] += 2 * stride
        else:
            s = p["site"]
            target = next(
                (
                    t
                    for t in tracks
                    if t.route == s["route"] and sorted(t.ends) == sorted(s["ends"])
                ),
                None,
            )
            pairs = (
                target.crossings(peak, project([s["lat"], s["lon"]])) if target else []
            )
            if not pairs:
                counts[p["id"]] = 0
                continue
            hit = np.array([x[0] for x in pairs])
            subset = rows[np.isin(g[rows, 4], g[hit, 4])]
            local = list(zip(np.searchsorted(subset, hit), [x[1] for x in pairs]))
            extra, _ = insert(g[subset], local, len(n.stops), 60)
            codes[subset] = -i
            extra[:, 4] += 3 * stride
        counts[p["id"]] = len(np.unique(extra[:, 4]))
        sets.append(extra)
        tags.append(np.full(len(extra), i, "i2"))
    # Variant IDs differ from published IDs by multiples of the trip count
    # so direction lookups remain valid for midnight spillovers.
    table = np.vstack(sets)
    perm = np.argsort(table[:, 0], kind="stable")
    return Bank(n, table[perm], np.concatenate(tags)[perm], counts)


class Bank:
    def __init__(self, n, g, tags, counts):
        self.g = g
        self.tags = tags
        self.stride = 4 * (len(n.stops) + 1)
        self.route_count = len(n.routes)
        self.counts = counts
        net = SimpleNamespace(stops=range(len(n.stops) + 1), _trips=n._trips)
        self.order, self.rank, self.follow = index(net, g)
        keys = group(n, g)
        self.seq = np.argsort(keys, kind="stable").astype("i4")
        self.keys, self.starts = np.unique(keys[self.seq], return_index=True)
        self.ptr = np.r_[self.starts, len(g)].astype("i4")


@njit(cache=True, nogil=True)
def available(tag, chosen, following):
    active = np.empty(len(tag), np.bool_)
    jump = following.copy()
    for k in range(len(tag) - 1, -1, -1):
        t = tag[k]
        active[k] = t == 0 or (chosen[abs(t)] if t > 0 else not chosen[-t])
        j = following[k]
        if j >= 0 and not active[j]:
            jump[k] = jump[j]
    return active, jump


@njit(cache=True, nogil=True)
def first_departure(g, order, rank, seq, keys, ptr, active, key, dst, ready, limit):
    ix = np.searchsorted(keys, key)
    if ix == len(keys) or keys[ix] != key:
        return -1, -1
    a, b = ptr[ix], ptr[ix + 1]
    while a < b:
        mid = (a + b) // 2
        if g[seq[mid], 0] < ready:
            a = mid + 1
        else:
            b = mid
    for j in range(a, ptr[ix + 1]):
        k = seq[j]
        if g[k, 0] > limit:
            break
        if not active[k] or g[k, 6] & 1:
            continue
        for pos in range(rank[k], len(order)):
            end = order[pos]
            if g[end, 4] != g[k, 4] or g[end, 1] > limit:
                break
            if g[end, 3] == dst and not g[end, 6] & 2:
                return k, end
    return -1, -1


@njit(cache=True, nogil=True)
def book(
    g,
    order,
    rank,
    seq,
    keys,
    ptr,
    active,
    legs,
    start,
    end,
    walk,
    depart,
    horizon,
    buffer,
    changed,
    stride,
    old,
    oldlast,
    oldarr,
):
    # Keep route and platform preferences fixed. Match each dated service
    # afresh, including extra departures. Never change shared templates.
    scheduled = np.full(len(start), -1, np.int32)
    final = start.copy()
    booked = np.empty_like(legs)
    for i in range(len(start)):
        if walk[i] < 0:
            continue
        if len(old) and start[i] < len(old):
            dirty = False
            for j in range(start[i], end[i]):
                if changed[legs[j, 0] // stride]:
                    dirty = True
                    break
            if not dirty:
                final[i] = oldlast[i]
                scheduled[i] = oldarr[i]
                for j in range(start[i], final[i]):
                    for c in range(3):
                        booked[j, c] = old[j, c]
                continue
        t = depart[i]
        limit = t + horizon - walk[i]
        for j in range(start[i], end[i]):
            key, dst, foot = legs[j]
            if j > start[i]:
                foot += buffer
            left, right = first_departure(
                g, order, rank, seq, keys, ptr, active, key, dst, t + foot, limit
            )
            if left < 0:
                break
            booked[j, 0] = left
            booked[j, 1] = right
            booked[j, 2] = foot
            t = g[right, 1]
        else:
            final[i] = end[i]
            scheduled[i] = t + walk[i]
    return booked, final, scheduled


def booking(bank, template, depart, chosen, horizon, buffer, base=None, lines=()):
    active, jump = available(bank.tags, chosen, bank.follow)
    changed = np.zeros(bank.route_count, bool)
    if base is not None:
        changed[list(lines)] = True
        old, oldlast, oldarr = base[1], base[3], base[4]
    else:
        old = np.empty((0, 3), "i4")
        oldlast = oldarr = np.empty(0, "i4")
    legs, last, arr = book(
        bank.g,
        bank.order,
        bank.rank,
        bank.seq,
        bank.keys,
        bank.ptr,
        active,
        template["legs"],
        template["start"],
        template["end"],
        template["walk"],
        depart,
        horizon,
        buffer,
        changed,
        bank.stride,
        old,
        oldlast,
        oldarr,
    )
    return jump, legs, template["start"], last, arr


def board(bank, assigned, cap, weight, grace, depart, ids):
    jump, legs, first, last, arr = assigned
    return replay(
        bank.g,
        bank.order,
        bank.rank,
        jump,
        cap,
        weight,
        grace,
        legs,
        first[ids],
        last[ids],
        depart[ids],
        arr[ids],
    )[:5]
