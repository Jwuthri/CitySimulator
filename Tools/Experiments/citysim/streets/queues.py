"""Dynamic, deterministic FIFO queues on directed approaches, in simulation seconds."""

import numpy as np
from numba import njit

START = 4 * 3600
BIN = 1800
BINS = 24


@njit(cache=True)
def green(t, phase, cycle):
    x = (t + phase) % cycle
    return t if x < cycle / 2 else t + cycle - x


@njit(cache=True)
def red_area(t, phase, cycle):
    # Integral of the wait an isolated car would experience at this light.
    x = t + phase
    remaining = min(cycle * 0.5, cycle - x % cycle)
    return (x // cycle + 1) * cycle * cycle / 8 - remaining * remaining / 2


@njit(cache=True)
def record(area, e, last, t, tail, phase, cycle):
    # Between two arrivals, delay for a hypothetical new vehicle declines
    # linearly until the queue clears. Deduct red time even an empty road incurs.
    a = max(START, last)
    b = min(tail, t, START + BIN * BINS)
    while a < b:
        slot = int((a - START) // BIN)
        end = min(b, START + (slot + 1) * BIN)
        extra = (tail - (a + end) * 0.5) * (end - a)
        if phase >= 0:
            extra -= red_area(end, phase, cycle) - red_area(a, phase, cycle)
        area[e, slot] += max(0.0, extra) / BIN
        a = end


@njit(cache=True, nogil=True)
def load(
    path,
    ptr,
    indices,
    depart,
    free,
    headway,
    phase,
    weight,
    cycle,
    active,
    crossings=None,
    peak_wait=None,
    trace=None,
):
    """One event per representative per approach. Integer arrival buckets,
    continuous headways. Stable FIFO for ties. No upstream spillback."""
    size = len(free)
    area = np.zeros((size, BINS), np.float32)
    volume = np.zeros((size, BINS), np.int32)
    last = np.zeros(size, np.int32)
    tail = np.zeros(size, np.float64)
    starts = ptr[indices]
    ends = ptr[indices + 1]
    finish = depart.copy()
    # A sorted calendar avoids heap operations on millions of arrivals.
    heads = np.full(48 * 3600, -1, np.int32)
    tails = heads.copy()
    nxt = np.full(len(indices), -1, np.int32)
    for i in range(len(indices)):
        if starts[i] == ends[i]:
            continue
        at = depart[i] + free[path[starts[i]]]
        if at < 0 or at >= len(heads):
            raise ValueError("Trip outside assignment clock")
        if heads[at] < 0:
            heads[at] = i
        else:
            nxt[tails[at]] = i
        tails[at] = i
    for t in range(len(heads)):
        i = heads[t]
        while i >= 0:
            following = nxt[i]
            e = path[starts[i]]
            p = phase[e]
            if i < active:
                record(area, e, last[e], t, tail[e], p, cycle)
                last[e] = t
                if START <= t < START + BINS * BIN:
                    volume[e, (t - START) // BIN] += weight
            # The next group requires weight vehicles of discharge time.
            allowed = tail[e] + headway[e]
            if p >= 0 and (tail[e] + p) % cycle + headway[e] >= cycle * 0.5:
                allowed += cycle * 0.5
            cross = max(float(t), allowed)
            if p >= 0:
                cross = green(cross, p, cycle)
            if i < active:
                tail[e] = cross
                if trace is not None:
                    # Reserve one slot per monitored link on each route.
                    lookup, cursor, visits, clock = trace
                    if lookup[e] >= 0:
                        j = cursor[i]
                        visits[j] = lookup[e]
                        clock[j] = int(cross)
                        cursor[i] += 1
                if peak_wait is not None and 6 * 3600 <= t < 10 * 3600:
                    peak_wait[e] += (np.ceil(cross) - t) * weight
                # A physical counter records passage, including a possible
                # move into the next interval while the vehicle is queued.
                if crossings is not None and START <= cross < START + BINS * BIN:
                    crossings[e, int((cross - START) // BIN)] += weight
            starts[i] += 1
            at = int(np.ceil(cross))
            if starts[i] == ends[i]:
                finish[i] = at
            else:
                at += free[path[starts[i]]]
                if at >= len(heads):
                    raise RuntimeError("Queue exceeds two days, reduce demand or check network")
                nxt[i] = -1
                if heads[at] < 0:
                    heads[at] = i
                else:
                    nxt[tails[at]] = i
                tails[at] = i
            i = following
    for e in range(size):
        if last[e] > 0:
            record(area, e, last[e], len(heads), tail[e], phase[e], cycle)
    return finish - depart, volume, area


def assign(
    r,
    data,
    ids,
    depart,
    weight,
    cycle=80,
    active=None,
    *,
    crossings=None,
    capacity=1.0,
    peak_wait=None,
    trace=None,
):
    if weight <= 0 or cycle < 30 or not 0 < capacity <= 2:
        raise ValueError("Check vehicle weight and signal cycle")
    phase = np.full(len(r.src), -1.0, dtype="f8")
    lit = r.control == 1
    # Opposite approaches share a phase. Cross streets use the other half.
    delta = r.pos[r.dst[lit]] - r.pos[r.src[lit]]
    axis = np.abs(delta[:, 0]) < 0.66 * np.abs(delta[:, 1])
    phase[lit] = (r.node[r.dst[lit]] % cycle + axis * cycle * 0.5) % cycle
    free = np.maximum(1, np.rint(r.free + np.array([0, 0, 4, 2])[r.control])).astype("i4")
    headway = 3600.0 * weight / np.maximum(1, r.rate * capacity)
    if np.any(headway[lit & (r.rate > 0)] >= cycle / 2):
        raise ValueError("Use smaller representative weight for the signal cycle")
    return load(
        data.path,
        data.ptr,
        ids,
        depart,
        free,
        headway,
        phase,
        weight,
        float(cycle),
        len(ids) if active is None else active,
        crossings,
        peak_wait,
        trace,
    )
