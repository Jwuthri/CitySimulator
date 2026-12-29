"""Station access, demand response and economic scenarios for Île-de-France."""

from pathlib import Path

from ..activity import RAIL
from ..gtfs import HOME

DATA = HOME / "demand" / "access"
ROOT = HOME / "access"
REFERENCE = Path(__file__).parent / "reference"
GATES = {
    "S72396": "Villetaneuse Université",
    "S426083": "Stains La Cerisaie",
    "S426093": "Dugny La Courneuve",
}
METRO = "M69884"
TARGETS = {**GATES, METRO: "Pointe du Lac"}
MODELS = ("household", "access", "feeder", "induced", "economic")
TRAIN = {
    "grid15.zip": "https://www.insee.fr/fr/statistiques/fichier/4176290/Filosofi2015_carreaux_200m_csv.zip",
    "flows16.zip": "https://www.insee.fr/fr/statistiques/fichier/4171554/base-texte-flux-mobilite-domicile-lieu-travail-2016.zip",
    "ferre-2016.zip": RAIL + "03dbbf888b1bb2386a2e5452861c5028",
}
