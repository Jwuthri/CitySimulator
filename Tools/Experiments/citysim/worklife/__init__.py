"""Work, household budgets and weekday travel in Île-de-France."""

from pathlib import Path

from ..gtfs import HOME

ROOT = HOME / "worklife"
DATA = HOME / "demand" / "worklife"
BASE = Path(__file__).parent
REFERENCE = BASE / "reference"
MODELS = {
    "flat": "No change",
    "economic": "Existing economics",
    "basket": "Regional spending",
    "jobs": "Workplace flows",
    "hybrid": "Remote work",
    "full": "Local income growth",
}
WEEK = ["Mon", "Tue", "Wed", "Thu", "Fri"]
YEARS = (2025, 2024)
