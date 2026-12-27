"""Array implementation of the Boarding queue for repeated daily assignment.

The clock, capacity units, priority order and retry policy match capacity.Boarding.
Keep one link per passenger because only their next boarding is pending.
"""

import numpy as np
from numba import njit


def index(n, g):
    order = np.lexsort((g[:, 7], g[:, 4])).astype("i4")
    rank = np.empty(len(g), dtype="i4")
    rank[order] = np.arange(len(g))
    direction = n._trips["direction"][g[:, 4] % len(n._trips)]
    key = (g[:, 5].astype("i8") * len(n.stops) + g[:, 2]) * 4 + direction
    seq = np.argsort(key, kind="stable")
    following = np.full(len(g), -1, dtype="i4")
    same = key[seq[:-1]] == key[seq[1:]]
    following[seq[:-1][same]] = seq[1:][same]
    return order, rank, following


@njit(cache=True)
def _next(g, order, rank, following, b, stop, ready, limit):
    b = following[b]
    while b >= 0 and g[b, 0] <= limit:
        if g[b, 0] >= ready and not g[b, 6] & 1:
            for j in range(rank[b], len(g)):
                k = order[j]
                if g[k, 4] != g[b, 4]:
                    break
                if g[k, 3] == stop and not g[k, 6] & 2:
                    return b, k
        b = following[b]
    return -1, -1


@njit(cache=True)
def _enter(head, after, times, row, i):
    other = head[row]
    prev = -1
    while other >= 0 and (times[other] < times[i] or (times[other] == times[i] and other < i)):
        prev = other
        other = after[other]
    after[i] = other
    if prev < 0:
        head[row] = i
    else:
        after[prev] = i


@njit(cache=True, nogil=True)
def replay(g, order, rank, following, cap, weight, grace, legs, first, last, depart, scheduled):
    count = len(first)
    head = np.full(len(g), -1, np.int32)
    after = np.empty(count, np.int32)
    ready = np.empty(count, np.int32)
    position = first.copy()
    ends = np.empty(count, np.int32)
    arrival = scheduled.copy()
    wait = np.zeros(count, np.int32)
    missed = np.zeros(count, np.int32)
    refused = np.zeros(count, np.int32)
    pressure = np.zeros(count, np.int32)
    avoid = np.full(count, -1, np.int32)
    onboard = np.zeros(len(g), np.int32)
    denied = np.zeros(len(g), np.int32)
    # Link each person boarded on this departure for end-of-boarding crowding.
    boarded = np.empty(count, np.int32)
    for i in range(count):
        if first[i] == last[i]:
            continue
        j = first[i]
        ready[i] = depart[i] + legs[j, 2]
        ends[i] = legs[j, 1]
        _enter(head, after, ready, legs[j, 0], i)
    for row in range(len(g)):
        i = head[row]
        if i < 0:
            continue
        used = rank[row]
        line = g[row, 5]
        when = g[row, 0]
        size = 0
        while i >= 0:
            person = i
            i = after[i]
            j = position[person]
            t = ready[person]
            end = ends[person]
            if t > when:
                raise RuntimeError("Passenger is not ready")
            if onboard[used] + weight > cap[line]:
                if not refused[person]:
                    avoid[person] = line
                refused[person] += 1
                denied[row] += weight
                b, e = _next(g, order, rank, following, row, g[end, 3], when, g[legs[j, 0], 0] + grace)
                if b < 0:
                    wait[person] += when - t
            else:
                for x in range(used, rank[end] + 1):
                    onboard[x] += weight
                boarded[size] = person
                size += 1
                wait[person] += when - t
                if j + 1 == last[person]:
                    arrival[person] += g[end, 1] - g[legs[j, 1], 1]
                    continue
                j += 1
                position[person] = j
                b = legs[j, 0]
                e = legs[j, 1]
                t = g[end, 1] + legs[j, 2]
                ready[person] = t
                if t > g[b, 0] or b <= row:
                    missed[person] += 1
                    b, e = _next(g, order, rank, following, b, g[e, 3], t, g[b, 0] + grace)
            if b < 0:
                arrival[person] = -3
            else:
                if b <= row:
                    raise RuntimeError("Invalid connection order")
                ends[person] = e
                _enter(head, after, ready, b, person)
        permille = onboard[used] * 1000 // cap[line]
        for j in range(size):
            i = boarded[j]
            if permille > pressure[i]:
                pressure[i] = permille
                if permille >= 900 and not refused[i]:
                    avoid[i] = line
    return arrival, wait, missed, refused, pressure, avoid, onboard[rank], denied
