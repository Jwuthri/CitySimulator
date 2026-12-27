"""Run or resume a Paris infill station search."""

import argparse
from pathlib import Path

from ..gtfs import TransitNetwork
from . import DATA
from .engine import RailLab
from .report import context, publish
from .search import search, suggest
from .validate import validate


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=DATA)
    parser.add_argument("--workers", type=int, choices=range(1, 17), default=8)
    parser.add_argument(
        "--rounds",
        type=int,
        default=6,
        help="Total completed rounds, including prior checkpoints",
    )
    parser.add_argument("--batch", type=int, default=6)
    parser.add_argument(
        "--sample",
        type=int,
        default=1800,
        help="Screening budget per peak and proposal",
    )
    parser.add_argument(
        "--finalists",
        type=int,
        default=3,
        choices=range(1, 13),
        help="New full replays to run. Retain prior validation results on extension.",
    )
    parser.add_argument(
        "--screen-only",
        action="store_true",
        help="Save learning rounds without the full boarding replay",
    )
    parser.add_argument(
        "--seconds", type=int, choices=range(20, 301), metavar="SECONDS", default=60
    )
    parser.add_argument("--seed", type=int, default=204)
    args = parser.parse_args()
    with TransitNetwork() as network:
        lab = RailLab(network, args.seconds)
        record = search(
            lab,
            args.output,
            args.rounds,
            args.batch,
            args.workers,
            args.sample,
            args.seed,
        )
        if args.screen_only:
            print(args.output / "search.json")
            return
        results = validate(lab, record, args.output, args.workers, args.finalists)
        upcoming = suggest(lab.atlas, args.output, record)
        report = publish(args.output, record, results, context(lab.atlas), upcoming)
    for r in results:
        s = r["proposal"]["site"]
        print(
            s["line"],
            s["name"],
            round(s["lat"], 6),
            round(s["lon"], 6),
            round(r["total"]["hours"], 2),
            "net passenger-hours saved",
        )
    print(
        "Recommended proposal",
        report["selected"] if report["selected"] is not None else "no build",
    )
    print(args.output / "report.json")


if __name__ == "__main__":
    main()
