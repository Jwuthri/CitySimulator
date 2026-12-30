"""Annual snapshots and held-out surface transit interventions."""

from pathlib import Path

from ..gtfs import HOME

ROOT = HOME / "years"
RAW = ROOT / "raw"
HERE = Path(__file__).parent
REFERENCE = HERE / "reference"
