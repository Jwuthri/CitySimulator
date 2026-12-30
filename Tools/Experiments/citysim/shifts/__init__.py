"""Matched seasonal surface-route experiments in Île-de-France."""

from pathlib import Path
from ..gtfs import HOME

HERE = Path(__file__).parent
ROOT = HOME / "shifts"
REFERENCE = HERE / "reference"
MODELS = ("previous", "network", "substitution", "induced", "development")
