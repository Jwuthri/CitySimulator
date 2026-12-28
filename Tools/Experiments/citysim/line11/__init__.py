"""Retrospective Line 11 forecasts. Outcomes are exclusively read by the score step."""

from ..gtfs import HOME

ROOT = HOME / "line11"
BEFORE = "2023-11-21"
DESIGN = "2024-06-18"
NEW = [
    "Serge Gainsbourg",
    "Romainville-Carnot",
    "Montreuil - Hôpital",
    "La Dhuys",
    "Coteaux Beauclair",
    "Rosny-Bois-Perrier",
]
# Gate IDs distinguish Métro from the existing RER E at Rosny.
GATES = {
    "Jourdain": 71868,
    "Place des Fêtes": 71885,
    "Télégraphe": 71870,
    "Porte des Lilas": 71889,
    "Mairie des Lilas": 71909,
    "Gambetta": 71808,
    "Porte de Bagnolet": 71799,
    "Gallieni": 71817,
    "Porte de Pantin": 71989,
    "Hoche": 72004,
    "Église de Pantin": 72024,
    "Bobigny-Pantin - Raymond Queneau": 72039,
    "Porte de Montreuil": 71710,
    "Robespierre": 71725,
    "Croix de Chavaux": 71756,
    "Mairie de Montreuil": 71785,
    "Château de Vincennes": 71634,
    "Noisy-le-Sec": 72041,
    "Rosny Bois Perrier": 426280,
    "Rosny-sous-Bois": 71935,
    "Bondy": 72037,
    "Pantin": 72421,
}
# Fixed before scoring. Western and southern metro station areas.
CONTROLS = [
    71132,
    71197,
    73657,
    71086,
    71243,
    71091,
    71113,
    71203,
    71408,
    71420,
    71100,
    71614,
]
LEGACY = [
    "Mairie des Lilas",
    "Porte des Lilas",
    "Gallieni",
    "Mairie de Montreuil",
    "Église de Pantin",
    "Croix de Chavaux",
]
BUSES = [
    "48",
    "76",
    "102",
    "105",
    "116",
    "118",
    "124",
    "127",
    "129",
    "145",
    "202",
    "221",
    "245",
    "301",
    "545",
    "318",
    "322",
    "121",
    "346",
]
BUS_TEST = ["48", "76", "105", "129", "322"]
FEED = "https://transport-data-gouv-fr-resource-history-prod.cellar-c2.services.clever-cloud.com/80921/80921."
SOURCES = {
    "paris-2023.zip": FEED + "20231117.120938.827618.zip",
    "design.zip": FEED + "20240611.060912.524921.zip",
    "grid.zip": "https://www.insee.fr/fr/statistiques/fichier/7655475/Filosofi2019_carreaux_200m_csv.zip",
}
FILES = {
    "ferre": {
        2023: "c46588b16704dd56dd252f97b4de05f1",
        2024: "a6affe8c455cbcb6b8340c199421349f",
        2025: "f23d8b3b613b51008b8419a33a47e0cf",
    },
    "surface": {
        2023: "3c86c4b775bf17334108d4c0325478c2",
        2024: "73c8353c8431e192a1c561e38487b963",
        2025: "d984443cbae831798250dcfa132df405",
    },
}


def validation_url(kind, year):
    return f"https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/histo-validations-reseau-{kind}/files/{FILES[kind][year]}"


SOURCES.update({kind + "-2023.zip": validation_url(kind, 2023) for kind in FILES})
