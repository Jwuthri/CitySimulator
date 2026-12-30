import argparse
from pathlib import Path

from ..gtfs import HOME
from .report import export
from .study import REFERENCE, forecast, score, study


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["forecast", "score", "report"])
    parser.add_argument("--folder", type=Path)
    parser.add_argument("--blind", action="store_true")
    args = parser.parse_args()
    out = args.folder or HOME / "journeys" / "trial"
    folder = out
    if args.action == "forecast":
        print(forecast(folder))
    elif args.action == "score":
        print(score(folder)["primary"])
    elif not args.folder and not (folder / "forecast.sha256").exists():
        folder = REFERENCE
        out = HOME / "journeys" / "study"
    blind = args.blind or args.action == "forecast"
    export(folder, out, blind)
    print(study(folder, blind)["sha"], out)


if __name__ == "__main__":
    main()
