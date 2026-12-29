"""Household travel, destination choice and the 2020 Line 14 north experiment."""

from pathlib import Path

from ..activity import RAIL, SOURCES
from ..gtfs import HOME

ROOT = HOME / "tours"
REFERENCE = Path(__file__).parent / "reference"
TRAIN = {k: v for k, v in SOURCES.items() if not k.startswith("ferre")}
TRAIN["ferre-2019.zip"] = RAIL + "6d7e7b859e6acac7bebad18bdb37bfc3"
GATES = {
    "M71475": "Pont Cardinet",
    "M72126": "Saint-Ouen",
    "M72168": "Mairie de Saint-Ouen",
    "M71545": "Porte de Clichy",
}
SHARED = {"M71545", "M72168"}
DATES = {
    "opening": [f"2020-12-{d}" for d in (15, 16, 17, 18)],
    "spring": [f"2021-03-{d:02d}" for d in (2, 3, 4, 9, 10, 11, 16, 17, 18)],
}
MODELS = ("regional", "activity", "household")


def targets(window):
    return [k for k in GATES if window == "spring" or k != "M71545"]
