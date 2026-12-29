"""Pre-pandemic extension hindcast. Outcome archives belong only to the scorer."""

from pathlib import Path

from ..gtfs import HOME

ROOT = HOME / "history"
DATA = HOME / "demand" / "history"
REFERENCE = Path(__file__).parent / "reference"
GATES = {"M74041": ("12", "Front Populaire"), "M70586": ("4", "Mairie de Montrouge")}
YEARS = (2015, 2016)
MODELS = ("regional", "household", "history", "calibrated")
