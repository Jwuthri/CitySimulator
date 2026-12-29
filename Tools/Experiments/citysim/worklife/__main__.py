"""Freeze forecasts first. Open outcomes and run contemporary scenarios separately."""

import argparse
import json
from pathlib import Path

from . import ROOT
from .report import export


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("action", choices=["forecast", "score", "latest", "report"])
    p.add_argument("--folder", type=Path, default=ROOT / "study")
    p.add_argument(
        "--blind", action="store_true", help="Export only the sealed predictions"
    )
    args = p.parse_args()
    if args.action == "forecast":
        from .forecast import run

        result, sha = run(args.folder)
        print(sha, flush=True)
        print(json.dumps({k: v["mean"] for k, v in result["models"].items()}, indent=2))
    elif args.action == "latest":
        from .forecast import latest

        record = latest(args.folder)
        print(json.dumps({k: v["mean"] for k, v in record["models"].items()}, indent=2))
    elif args.action == "score":
        from .score import score

        print(json.dumps(score(args.folder)["metrics"], indent=2))
    export(args.folder, args.action == "forecast" or args.blind)


if __name__ == "__main__":
    main()
