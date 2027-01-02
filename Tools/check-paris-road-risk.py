#!/usr/bin/env python3
"""Offline BAAC calibration checks. --source also rebuilds in memory."""
import argparse
import json
import math
import sys

sys.dont_write_bytecode = True
from Maps import paris_road_risk as risk


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", action="store_true")
    args = parser.parse_args()
    raw = risk.OUTPUT.read_text(encoding="utf-8")
    d = json.loads(raw)
    assert set(d) == {"department24", "mapped24", "department25", "mapped25", "hours", "areas"}
    assert (d["department24"], d["mapped24"], d["department25"], d["mapped25"]) == (4191, 2883, 3681, 2568)
    hours = d["hours"]
    assert len(hours) == 24 and min(hours) == 23 and max(hours) == hours[9] == 190
    assert sum(hours) == 2568
    areas = d["areas"]
    assert len(areas) == 63
    ids = [a["index"] for a in areas]
    assert ids == sorted(set(ids)) and 0 <= ids[0] <= ids[-1] < 64
    for a in areas:
        assert set(a) == {"index", "recent", "wet", "periods"}
        assert len(a["periods"]) == 4 and min(a["periods"]) >= 0
        assert 0 <= min(a["wet"], a["recent"]) <= max(a["wet"], a["recent"]) <= sum(a["periods"])
        for k in (a["index"] % 8, a["index"] // 8):
            assert 496 < 504 + 1024*k < 8176 - 496
    totals = list(map(sum, zip(*(a["periods"] for a in areas))))
    assert totals == [596, 1423, 2016, 1416]
    assert sum(a["wet"] for a in areas) == 799 and sum(a["recent"] for a in areas) == 2568
    for rain in (0, .5, 1):
        annual = 0
        for hour, n in enumerate(hours):
            p = hour // 6
            weights = [.75*a["periods"][p]/totals[p] + .25*((1-.5*rain)*sum(a["periods"])/5451
                                                           + .5*rain*a["wet"]/799) for a in areas]
            assert min(weights) > 0 and math.isclose(sum(weights), 1)
            annual += sum(weights) * n
        assert math.isclose(annual, 2568)
    if args.source:
        if raw != risk.encode(risk.build()):
            raise ValueError("Source rebuild differs from packaged BAAC")
        print("Both pinned BAAC files reproduce packaged aggregates")
    print("63 sectors, 5451 pooled, 2568 in 2025, 24 normalized hours, 3 rain levels passed")


if __name__ == "__main__":
    main()
