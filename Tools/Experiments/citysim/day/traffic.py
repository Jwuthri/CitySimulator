"""Second-resolution directed FIFO links with finite receiving storage."""

import numpy as np
from numba import njit

DAY = 86400


@njit(cache=True)
def push(head, nxt, i, t):
    if t < 0 or t >= len(head):
        raise RuntimeError("Road queues exceeded the two-day drain period")
    nxt[i] = head[t]
    head[t] = i


@njit(cache=True)
def signal(t, offset, axis, split):
    phase = (t + offset) % 80
    if axis:
        return max(0, split - phase)
    return 80 - phase if phase >= split else 0


@njit(cache=True)
def loop(blocked, e, f):
    # One packet may enter a full link to break a circular wait. Keep the
    # packet on its route and charge the receiving link for the excess.
    for _ in range(len(blocked)):
        if f == e:
            return True
        if f < 0:
            break
        f = blocked[f]
    return False


@njit(cache=True, nogil=True)
def simulate(
    path,
    ptr,
    rows,
    depart,
    following,
    stay,
    free,
    storage,
    headway,
    offset,
    axis,
    angle,
    zone,
    dark,
    split,
    closure,
    start,
    end,
):
    """Only heads of link queues are scheduled. A vehicle blocked at a
    junction continues to occupy its old link. Origins queue off-network."""
    n, m = len(rows), len(free)
    size = np.zeros(m, np.int32)
    first = np.full(m, -1, np.int32)
    last = first.copy()
    blocked = first.copy()
    served = np.full(m, -3600, np.int32)
    next_car = np.full(n, -1, np.int32)
    nxt = next_car.copy()
    event = np.full(2 * DAY, -1, np.int32)
    position = ptr[rows]
    stop = ptr[rows + 1]
    ready = np.full(n, -1, np.int32)
    finish = ready.copy()
    leave = depart.copy()
    # Aggregate shared-lane impedances by entry hour. Each packet is one
    # representative, including during the post-midnight drain.
    delay = np.zeros((m, 24), np.float32)
    count = np.zeros((m, 24), np.int32)
    stats = np.zeros((len(dark), 24, 7), np.int64)
    root = np.ones(n, np.bool_)
    for i in range(n):
        if following[i] >= 0:
            root[following[i]] = False
    for i in range(n - 1, -1, -1):
        if root[i]:
            push(event, nxt, i, leave[i])
    for t in range(len(event)):
        while event[t] >= 0:
            i = event[t]
            event[t] = nxt[i]
            pos = position[i]
            e = -1
            f = -1
            if pos < stop[i]:
                if ready[i] < 0:
                    f = path[pos]
                    if size[f] >= storage[f]:
                        stats[zone[f], min(23, t // 3600), 3] += 5
                        push(event, nxt, i, t + 5)
                        continue
                else:
                    e = path[pos]
                    if pos + 1 < stop[i]:
                        f = path[pos + 1]
                    h = min(t // 3600, 23)
                    j = zone[e]
                    lit = offset[e] >= 0
                    off = lit and t < DAY and dark[j, t // 900]
                    turn = 0
                    if f >= 0 and lit:
                        d = (angle[f] - angle[e] + 540) % 360 - 180
                        turn = 3 if d < -45 else (1 if d > 45 else 0)
                    # Stop-controlled fallback under loss of signal power.
                    gap = headway[e] + turn
                    if off:
                        gap = gap * 2 + 5
                    at = max(t, served[e] + gap, ready[i] + (5 if off else 0))
                    if e == closure and start <= t < end:
                        at = max(end, at)
                    if lit and not off:
                        at += signal(at, offset[e], axis[e], split[j])
                    if at > t:
                        push(event, nxt, i, at)
                        continue
                    if f >= 0 and size[f] >= storage[f]:
                        # A vertical overflow queue beyond 90 seconds prevents
                        # packet-sized links from locking an entire district.
                        if t - ready[i] < 90 and not loop(blocked, e, f):
                            blocked[e] = f
                            stats[j, h, 1] += 5
                            push(event, nxt, i, t + 5)
                            continue
                        stats[j, h, 2] += 1
                    blocked[e] = -1
                    # Count only time above the normal empty-road red wait.
                    normal = signal(ready[i], offset[e], axis[e], 40) if lit else 0
                    wait = max(0, t - ready[i] - normal)
                    slot = min(23, ready[i] // 3600)
                    delay[e, slot] += wait
                    count[e, slot] += 1
                    stats[j, h, 0] += wait
                    stats[j, h, 4] += 1
                    stats[j, h, 5] += free[e]
                    stats[j, h, 6] += off
                    served[e] = t
                    size[e] -= 1
                    a = next_car[i]
                    first[e] = a
                    if a >= 0:
                        push(event, nxt, a, max(t + 1, ready[a]))
                    position[i] += 1
            if f >= 0:
                ready[i] = t + free[f]
                next_car[i] = -1
                if size[f] == 0:
                    first[f] = i
                    push(event, nxt, i, ready[i])
                else:
                    next_car[last[f]] = i
                last[f] = i
                size[f] += 1
            else:
                finish[i] = t
                k = following[i]
                if k >= 0:
                    leave[k] = max(leave[k], t + stay[i])
                    push(event, nxt, k, leave[k])
    if np.any(finish < 0):
        raise RuntimeError("Lost an active vehicle")
    return leave, finish, delay, count, stats


def geometry(r, weight):
    lanes = np.maximum(1, r.lanes.astype(int) - r.bus)
    # Round storage up to complete packets, allow an approach and one in transit.
    storage = np.maximum(2, np.ceil(r.metres * lanes / (7.5 * weight))).astype("i4")
    gap = np.maximum(1, np.rint(3600 * weight / np.maximum(r.rate, 1))).astype("i4")
    free = np.maximum(1, np.rint(r.free + np.array([0, 0, 4, 2])[r.control])).astype(
        "i4"
    )
    phase = np.where(r.control == 1, r.node[r.dst] % 80, -1).astype("i4")
    dy, dx = (r.pos[r.dst] - r.pos[r.src]).T
    angle = np.rint(np.degrees(np.arctan2(dx * 0.66, dy))).astype("i4")
    return free, storage, gap, phase, abs(dy) < abs(dx) * 0.66, angle
