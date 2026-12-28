"""Standalone, pre-outcome forecast. Never import outcome readers here."""

import json
from hashlib import sha256
from pathlib import Path
from statistics import median

from ..gtfs.census import DATA, MOBILITY, digest
from . import BEFORE, BUS_TEST, DESIGN, LEGACY, NEW, ROOT, SOURCES
from .agents import YEARS, predict
from .inputs import baseline, prepare, profiles, sample_days
from .supply import supply


def canonical(data):
    return json.dumps(
        data, sort_keys=True, allow_nan=False, ensure_ascii=False, separators=(",", ":")
    ).encode()


def seal(folder, record):
    payload = canonical(record)
    folder.mkdir(parents=True, exist_ok=False)
    (folder / "forecast.json").write_bytes(payload)
    sha = sha256(payload).hexdigest()
    (folder / "forecast.sha256").write_text(sha + "\n")
    return sha


def load(folder):
    payload = (folder / "forecast.json").read_bytes()
    sha = sha256(payload).hexdigest()
    if sha != (folder / "forecast.sha256").read_text().strip():
        raise ValueError("Forecast has changed since locking")
    return json.loads(payload), sha


def run(folder):
    if folder.exists():
        raise FileExistsError("Select an unused forecast directory")
    hashes = prepare()
    counts, controls, small = baseline()
    demand, states = supply()
    result = predict(demand, states, counts, controls, profiles())
    targets = NEW + LEGACY + ["Bus " + n for n in BUS_TEST]
    for y in YEARS:
        if set(result["ensemble"][str(y)]["package"]["forecast"]) != set(targets):
            raise ValueError("Missing forecast targets")
    hashes[MOBILITY] = digest(DATA / MOBILITY)
    code = Path(__file__).parent
    result.update(
        version=1,
        before=BEFORE,
        design=DESIGN,
        opening="2024-06-13",
        files=hashes,
        sources=SOURCES,
        code={
            p.name: digest(p)
            for p in code.glob("*.py")
            if p.stem
            in (
                "__init__",
                "inputs",
                "supply",
                "operations",
                "population",
                "agents",
                "forecast",
            )
        },
        dates={str(y): sample_days(y) for y in (2023, *YEARS)},
        small=small,
        new=NEW,
        legacy=LEGACY,
        targets=targets,
        naive={k: counts.get(k, median(counts[x] for x in LEGACY)) for k in targets},
        protocol="Mean daily ticket validations. New metro gates only, excluding RER. Existing metro and bus versus 2023. Raw WAPE and signed errors. Median control growth only for secondary rail diagnostics.",
    )
    return seal(folder, result)


if __name__ == "__main__":
    import argparse

    cli = argparse.ArgumentParser()
    cli.add_argument("--folder", type=Path, default=ROOT / "study")
    print(run(cli.parse_args().folder))
