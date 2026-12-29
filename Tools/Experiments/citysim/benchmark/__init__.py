"""Cross-project validation of station demand. Only the scorer reads test counts."""

from ..gtfs import HOME
from ..line11 import FEED

ROOT = HOME / "benchmark"
SCHEDULES = {
    2024: ("2024-11-19", FEED + "20241108.181101.572310.zip"),
    2025: ("2025-11-18", FEED + "20251107.161533.959827.zip"),
}

# Key = operator family and IDFM station area. Existing station areas keep
# their entire family's validations because the ticket data cannot isolate lines.
CALIBRATION = {
    "M490779": "Serge Gainsbourg",
    "M71947": "Romainville-Carnot",
    "M71897": "Montreuil - Hôpital",
    "M490782": "La Dhuys",
    "M490783": "Coteaux Beauclair",
    "M426280": "Rosny-Bois-Perrier",
}
TESTS = {
    "Line 14": {
        "M490784": "Saint-Denis Pleyel",
        "M70645": "Maison Blanche",
        "M70445": "Hôpital Bicêtre",
        "M478860": "Villejuif – Gustave Roussy",
        "M69974": "L’Haÿ-les-Roses",
        "M73753": "Chevilly-Larue",
        "M69677": "Thiais – Orly",
        "M63284": "Aéroport d’Orly",
    },
    "RER E": {
        "S71379": "Neuilly – Porte Maillot",
        "S71517": "La Défense",
        "S488087": "Nanterre-la-Folie",
    },
}
SHARED = {"M70645", "S71379", "S71517"}
YEARS = (2024, 2025)
MODEL = "Calibrated"
RAW = "Before calibration"
SIMPLE = "2023 comparison"


def targets(project, year):
    return {
        k: v for k, v in TESTS[project].items() if not (k == "M478860" and year == 2024)
    }
