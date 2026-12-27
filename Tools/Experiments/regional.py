"""Repeatable timetable comparison with the city's own origin/destination sample."""

import json

from citysim import Lab
from citysim.gtfs import HOME, TransitNetwork
from citysim.gtfs.demand import evaluate


def main():
    bundle = HOME / "CityWorker.app"
    lab = Lab(app=bundle if bundle.exists() else None)
    snapshot = lab.snapshot("paris", warmup=2)
    snapshot.save(HOME / "paris.json")
    commuters = lab.commuters(snapshot)
    with TransitNetwork() as network:
        day = "2027-01-05"
        runs = {}
        for label, closed in (("baseline", []), ("without_metro_1", ["IDFM:C01371"])):
            runs[label] = evaluate(network, commuters, day, sample=40, closed_routes=closed)
            print(label, {k: v for k, v in runs[label].items() if k != "outcomes"})
        (HOME / "commutes.json").write_text(
            json.dumps({"snapshot": snapshot.id, "runs": runs}, indent=2, ensure_ascii=False)
        )


if __name__ == "__main__":
    main()
