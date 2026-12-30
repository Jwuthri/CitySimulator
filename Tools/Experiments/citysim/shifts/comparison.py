"""Same scoring windows and matched reference lines for every version."""

from collections import Counter

import numpy as np
from scipy.spatial import cKDTree

from ..years.network import change
from . import supply


def pools(panel, cases):
    groups, excluded = supply.registry()
    excluded.update(r["group"] for r in cases)
    multiplicity = Counter(groups.values())
    by_window = {}
    for end in sorted({r["end"] for r in cases}):
        before = panel[str(int(end) - 100)]["routes"]
        after = panel[end]["routes"]
        peers = {}
        for k, a in before.items():
            g = groups.get(k)
            if (
                not g
                or g in excluded
                or multiplicity[g] > 1
                or a["mode"] != "bus"
                or a["runs"] < 16
            ):
                continue
            b = after.get(k)
            if not b or b["mode"] != "bus" or not 0.85 < b["runs"] / a["runs"] < 1.15:
                continue
            if change(a, b) or change(b, a):
                continue
            if np.mean(cKDTree(b["xy"]).query(a["xy"])[0] < 220) < 0.9:
                continue
            peers[g] = np.mean(a["xy"], axis=0)
        by_window[end] = peers
    return by_window
