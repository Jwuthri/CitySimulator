"""Run from the repository root with python3 Tools/Experiments/search_city.py."""
import argparse
import os

from citysim import Lab, LiveCity
from citysim.lab import ROOT


def main():
    parser = argparse.ArgumentParser(description="Search the active game or a fresh Port Azure snapshot")
    parser.add_argument("question", nargs="?", default="find me all the ingénieurs eating at macdo now")
    parser.add_argument("--live", action="store_true", help="Use the running player and its clock")
    parser.add_argument("--pid", type=int, help="Choose a player when more than one is open")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--clear", action="store_true", help="Clear live pins")
    mode.add_argument("--current", action="store_true", help="Read live matches without changing the map")
    parser.add_argument("--at", help="Snapshot time, default 18:00")
    parser.add_argument("--provider", default="local",
                        choices=["local", "ollama", "codex", "claude-code", "openai", "claude", "openrouter", "custom"])
    parser.add_argument("--model", default="")
    parser.add_argument("--base-url", default="")
    args = parser.parse_args()
    if args.live:
        if args.at or args.provider != "local" or args.model or args.base_url:
            parser.error("--live uses the game clock and local filters. Omit snapshot and provider options.")
        game = LiveCity(pid=args.pid)
        if args.clear:
            report = game.clear()
        elif args.current:
            report = game.current()
        else:
            report = game.search(args.question)
    else:
        if args.clear or args.current or args.pid is not None:
            parser.error("--clear, --current and --pid require --live")
        preview = ROOT / "Build/Fusion-AI-Preview/CityWorker.app"
        lab = Lab(app=os.getenv("CITYSIM_APP") or (preview if preview.is_dir() else None))
        city = lab.snapshot("azure")
        report = lab.search(city, args.question, at=args.at or "18:00", provider=args.provider,
                            model=args.model, base_url=args.base_url,
                            api_key=os.getenv("CITYSIM_CUSTOM_KEY") if args.provider == "custom" else None)
    print(f"{report['at']}  {report['query']}  ({report['total']} found)")
    for hit in report["results"]:
        location = "heading to" if hit["traveling"] else "at"
        person = f"  #{hit['id']}  {hit['job']}  {hit['activity']}" if hit["type"] == "resident" else ""
        print(f"{hit['name']}{person}  {location} lot {hit['lot']}")


if __name__ == "__main__":
    main()
