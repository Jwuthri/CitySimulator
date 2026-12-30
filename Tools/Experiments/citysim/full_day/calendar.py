"""Account for published weekday service cuts or extras in each ticket window."""

import numpy as np

from ..gtfs import TransitNetwork
from ..shifts import supply, tickets


def schedules(cases):
    calendar = {}
    for m in sorted({r[k] for r in cases for k in ["start", "end"]}):
        path = supply.COMMON / "design" if m == "202406" else supply.ROOT / m
        day = supply.network(m)["date"]
        with TransitNetwork(path) as n:
            dates = [
                d.isoformat()
                for d in tickets.dates(m)
                if n.meta["start"] <= d.isoformat() <= n.meta["end"]
            ]

            def runs(d):
                return np.bincount(
                    n._trips["route"][n._active(d)], minlength=len(n.routes)
                )

            daily = np.array([runs(d) for d in dates])
            baseline = runs(day)
            calendar[m] = {}
            for r in cases:
                if m not in [r["start"], r["end"]]:
                    continue
                k = r["key"]
                i = n.route_key[k]
                count = daily[:, i]
                calendar[m][k] = {
                    "days": len(dates),
                    "low": [d for d, c in zip(dates, count) if c < 0.8 * baseline[i]],
                    "ratio": float(count.mean() / baseline[i]),
                }
    return calendar
