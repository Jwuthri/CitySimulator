"""Regression coordinates from the original seven-city road-ends.csv audit."""
import csv
import math
import sys
from collections import Counter
from pathlib import Path

# Local metres from the shipped OpenStreetMap / OpenFreeMap surveys (ODbL).
# Revisit expectations against the source when the bundled surveys change.
APPROACHES = [
    (5, 5677.28, 5856.10, "Access"),
    (6, 8070.38, 6763.20, "Boundary"),
    (7, 2319.99, 1640.56, "Boundary"),
    (8, 807.02, 3175.74, "Access"),
    (8, 50.69, 258.95, "Surface"),
    (8, 2034.61, 5354.41, "Access"),
    (8, 2840.00, 7327.56, "IncomingOnly"),
    (8, 5149.87, 4132.02, "Access"),
    (8, 4757.02, 4310.05, "Access"),
    (8, 4832.47, 4182.94, "Surface"),
    (8, 5095.23, 5275.99, "Surface"),
    (8, 5092.59, 2903.27, "Access"),
    (8, 5386.62, 3671.91, "Access"),
    (8, 4364.55, 422.48, "Access"),
    (8, 4439.48, 438.22, "Access"),
    (8, 5565.76, 4237.20, "Access"),
    (8, 6966.92, 2122.83, "Surface"),
    (8, 7091.79, 4182.20, "Access"),
    (8, 7025.27, 4173.28, "Access"),
    (8, 7972.63, 3036.00, "Boundary"),
    (8, 7699.09, -7.16, "Boundary"),
    (9, 355.79, 4769.98, "Boundary"),
    (9, 43.41, 1576.82, "Boundary"),
    (9, 42.44, 1584.58, "Boundary"),
    (9, 3429.14, 3467.10, "Surface"),
    (10, 126.96, 5305.38, "Boundary"),
    (10, 148.02, 5279.40, "Boundary"),
    (10, 1212.87, 2134.12, "Surface"),
    (10, 61.11, 860.06, "Boundary"),
    (10, 862.10, 76.10, "Boundary"),
    (10, 857.62, 57.28, "Boundary"),
    (10, 1435.07, 3926.05, "IncomingOnly"),
    (10, 5399.70, 2739.79, "Access"),
    (11, 7162.53, 78.71, "Boundary"),
]


def load(path):
    with path.open(encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def verify(root):
    results = []
    for city in range(5, 12):
        folder = root/str(city)
        ends = load(folder/"tunnel-ends.csv")
        drives = load(folder/"crossings.csv")
        assert drives and all(r["result"] == "pass" for r in drives), city
        assert len(drives) == sum(int(r["approach"]) >= 0 for r in ends), city
        for row in ends:
            assert row["outlet"] != "Unknown", row
            if row["outlet"] in ("Access", "IncomingOnly"):
                assert int(row["approach"]) < 0, row
            if row["outlet"] == "Boundary":
                assert any(float(row[k]) <= -7.99 or float(row[k]) >= 8183.99 for k in ("end_x", "end_z")), row
        for key, x, z, expected in APPROACHES:
            if key != city:
                continue
            hits = [r for r in ends if math.dist((x,z), (float(r["x"]),float(r["z"]))) < .81]
            assert len(hits) == 1, (city, x, z, hits)
            row = hits[0]
            assert row["outlet"] == expected, (city, row)
            driven = any((d["entry_x"], d["entry_z"], d["exit_x"], d["exit_z"]) ==
                         (row["x"], row["z"], row["end_x"], row["end_z"]) for d in drives)
            assert driven == (int(row["approach"]) >= 0), row
            status = "driven" if driven else "restricted" if expected in ("Surface", "Boundary") else "no through traffic"
            results.append((city, x, z, row["end_x"], row["end_z"], expected, status))
    with (root/"approaches.csv").open("w", newline="") as out:
        writer = csv.writer(out)
        writer.writerow(["city", "entry_x", "entry_z", "end_x", "end_z", "outlet", "test"])
        writer.writerows(results)
    print(len(results), "approaches", Counter(r[-2:] for r in results))


if __name__ == "__main__":
    verify(Path(sys.argv[1]))
