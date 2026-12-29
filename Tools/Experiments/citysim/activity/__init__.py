"""Activity chains for Île-de-France and a retrospective 2022 holdout."""

from pathlib import Path

from ..gtfs import HOME
from ..line11 import ROOT as SHARED
from ..line11 import SOURCES as ARCHIVES

DATA = HOME / "demand" / "activity"
ROOT = HOME / "activity"
REFERENCE = Path(__file__).parent / "reference"
RAIL = "https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/histo-validations-reseau-ferre/files/"
SOURCES = {
    "emp.zip": "https://www.statistiques.developpement-durable.gouv.fr/media/5052/download?inline",
    "bpe.zip": "https://static.data.gouv.fr/resources/equipements-geolocalises-commerce-services-sante-en-2021/20230131-181325/bpe21-ensemble-xy-csv.zip",
    "mob.zip": "https://www.insee.fr/fr/statistiques/fichier/6456056/RP2019_mobpro_csv.zip",
    "grid.zip": ARCHIVES["grid.zip"],
    "paris-2023.zip": ARCHIVES["paris-2023.zip"],
    "ferre-2021.zip": RAIL + "e35b9ec0a183a8f2c7a8537dd43b124c",
}
TARGETS = {
    "M70441": ("4", "Barbara"),
    "M483315": ("4", "Bagneux – Lucie Aubrac"),
    "M72491": ("12", "Aimé Césaire"),
    "M72524": ("12", "Mairie d’Aubervilliers"),
}
REGIONS = ["Paris", "Inner suburbs", "Outer suburbs"]
AGES = ["6–17", "18–24", "25–64", "65+"]
PURPOSES = [
    "Home",
    "Work",
    "Education",
    "Shopping",
    "Care",
    "Errands",
    "Visits",
    "Escort",
    "Leisure",
    "Meals",
]
MODES = ["Walk", "Cycle", "Motor vehicle", "Bus or tram", "Rail", "Other"]


def archive(name):
    return (SHARED / "raw" if name in ("grid.zip", "paris-2023.zip") else DATA) / name
