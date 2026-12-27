"""Run from the repository root with python3 Tools/Experiments/search_city.py."""
import argparse
import os

from citysim import Lab
from citysim.lab import ROOT


def main():
    parser = argparse.ArgumentParser(description="Search a fresh Port Azure snapshot")
    parser.add_argument("question", nargs="?", default="find me all the ingénieurs eating at macdo now")
    parser.add_argument("--at", default="18:00")
    parser.add_argument("--provider", default="local",
                        choices=["local", "ollama", "codex", "claude-code", "openai", "claude", "openrouter", "custom"])
    parser.add_argument("--model", default="")
    parser.add_argument("--base-url", default="")
    args = parser.parse_args()
    preview = ROOT / "Build/Fusion-AI-Preview/CityWorker.app"
    lab = Lab(app=os.getenv("CITYSIM_APP") or (preview if preview.is_dir() else None))
    city = lab.snapshot("azure")
    report = lab.search(city, args.question, at=args.at, provider=args.provider,
                        model=args.model, base_url=args.base_url,
                        api_key=os.getenv("CITYSIM_CUSTOM_KEY") if args.provider == "custom" else None)
    print(f"{report['at']}  {report['query']}  ({report['total']} found)")
    for hit in report["results"]:
        location = "heading to" if hit["traveling"] else "at"
        person = f"  #{hit['id']}  {hit['job']}  {hit['activity']}" if hit["type"] == "resident" else ""
        print(f"{hit['name']}{person}  {location} lot {hit['lot']}")


if __name__ == "__main__":
    main()
