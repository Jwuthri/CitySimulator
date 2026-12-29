"""Run the household model and its staged Line 14 north comparison."""

import argparse
import json
from pathlib import Path

from ..activity.population import SEED, WEIGHT
from . import ROOT
from .forecast import run
from .inspect_day import household, load_day
from .report import export
from .score import score


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    subs = cli.add_subparsers(dest="action", required=True)
    for name in ("forecast", "score", "report", "family"):
        cmd = subs.add_parser(name)
        cmd.add_argument("--folder", type=Path, default=ROOT / "study")
        if name == "forecast":
            cmd.add_argument("--weight", type=int, default=WEIGHT)
            cmd.add_argument("--seed", type=int, default=SEED)
        elif name == "family":
            cmd.add_argument("member", type=int)
        elif name == "report":
            cmd.add_argument("--blind", action="store_true")
    args = cli.parse_args()
    if args.action == "forecast":
        _, sha = run(args.folder, args.weight, args.seed)
        print(sha)
        export(args.folder, True)
    elif args.action == "score":
        print(json.dumps(score(args.folder)["scores"], indent=2))
        export(args.folder)
    elif args.action == "family":
        print(
            json.dumps(
                household(load_day(args.folder), args.member),
                ensure_ascii=False,
                indent=2,
            )
        )
    else:
        export(args.folder, args.blind)


if __name__ == "__main__":
    main()
