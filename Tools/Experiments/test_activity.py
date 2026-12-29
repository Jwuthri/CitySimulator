"""Activity-day invariants, synthetic travel and two-stage extension benchmark."""

import json
import shutil
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch
from zipfile import ZipFile

import numpy as np

from citysim.activity import REFERENCE, SOURCES, TARGETS
from citysim.activity.forecast import fit
from citysim.activity.population import origins, sample, validate
from citysim.activity.rail import Service, allocate
from citysim.activity.report import export, payload
from citysim.activity.score import compare, identify, score, study
from citysim.activity.sources import inactivity, pattern, purpose
from citysim.activity.tickets import validations
from citysim.activity.timeline import check_walks, occupancy, snapshot
from citysim.line11.inputs import sample_days


def day():
    return {
        "home": np.array([[0.0, 0.0], [2.0, 2.0]]),
        "destination": np.array([[5000.0, 0.0], [0.0, 0.0]]),
        "purpose": np.array([1, 0]),
        "metres": np.array([5100.0, 5100.0]),
        "mass": np.array([7.0, 3.0]),
        "region": np.array([0, 1]),
        "mode": np.array([4, 4]),
        "person": np.array([0, 0]),
        "step": np.array([0, 1]),
        "offsets": np.array([0, 2, 2]),
        "depart": np.array([480, 1020]),
        "arrive": np.array([510, 1050]),
    }


class Population(unittest.TestCase):
    def test_schedule(self):
        self.assertEqual(
            [purpose(c) for c in ("1.4", "6.2", "9.1", "3.1", "7.3", "1.1")],
            [2, 7, 1, 4, 9, 0],
        )
        row = {
            "num_dep": 1,
            "nb_dep": 2,
            "MOTPREC": "1.1",
            "MMOTIFDES": "9.1",
            "REG_DES": "Ile-de-France",
            "mobloc": "1",
            "MDISTTOT_fin": "3.4",
            "MORIHDEP": "8:10:00",
            "MDESHARR": "8:40:00",
            "POND_JOUR": "120",
            "MMOY1S": "5.1",
            "MMOY2S": "5.7",
            "MMOY3S": "",
            "MMOY4S": "",
        }
        back = dict(
            row, num_dep=2, MMOTIFDES="1.1", MORIHDEP="17:00:00", MDESHARR="17:30:00"
        )
        self.assertEqual(
            pattern([back, row])[1][0], (490, 520, 1, 4, 3400, True, False)
        )
        self.assertIsNone(pattern([row]))
        self.assertIsNone(pattern([row, dict(back, MORIHDEP="08:30:00")]))
        self.assertIsNone(pattern([row, dict(back, mobloc="0")]))

    def test_weekday_flags(self):
        person = {"MIMMOSEM": "2", "MDATE_jour": "vendredi", "MDATE_delai": "3"}
        person.update({"IMMODEP_" + c: int(c in "ABD") for c in "ABCDEFG"})
        self.assertEqual(inactivity(person), 0.2)
        self.assertEqual(inactivity({"MIMMOSEM": "1"}), 1)

    def test_sampling_retains_population_at_different_weights(self):
        templates = {
            (r, a): [
                (
                    1,
                    [
                        (510, 540, 1, 4, 2000, True, False),
                        (990, 1020, 0, 4, 2000, False, False),
                    ],
                )
            ]
            for r in range(3)
            for a in range(4)
        }
        rates = {k: float(k[0] == 0) for k in templates}
        with patch(
            "citysim.activity.population.diaries", return_value=(templates, rates, {})
        ):
            for weight in (1, 5, 20):
                p, _ = sample(
                    np.array(["75101", "92002", "77001"]),
                    np.full((3, 4), 21.5),
                    np.random.default_rng(5),
                    weight,
                )
                self.assertAlmostEqual(p["mass"].sum(), 258)
                self.assertAlmostEqual(p["mass"][p["person"]].sum(), 344)
                self.assertFalse(np.any(p["region"][p["person"]] == 0))
                self.assertTrue(np.all(p["mass"] <= weight))

    def test_conservation_and_boundaries(self):
        p = day()
        validate(p)
        np.testing.assert_equal(origins(p), [[0, 0], [5000, 0]])
        counts = occupancy(p)
        np.testing.assert_allclose(counts.sum((0, 1)), 10)
        for minute, activity in (
            (479, "Home"),
            (480, "In transit"),
            (510, "Work"),
            (1020, "In transit"),
            (1050, "Home"),
        ):
            self.assertEqual(snapshot(counts, minute)["Paris"][activity], 7)
        with self.assertRaises(ValueError):
            snapshot(counts, 1440)
        p["depart"][1] = 490
        with self.assertRaises(ValueError):
            validate(p)

    def test_walk_feasibility_check(self):
        p = day()
        p["mode"][:] = 0
        self.assertEqual(check_walks(p), 0)
        p["arrive"][0] = 495
        self.assertEqual(check_walks(p), 0.5)

    def test_capacity_of_entry_choice(self):
        net = SimpleNamespace(
            keys=list("abcd"),
            xy=np.array([[0, 0], [5000, 0], [10000, 0], [15000, 0]]),
            connectors=np.zeros(4),
        )
        service = Service(net, np.full((4, 4), 10.0), np.ones((4, 24)) * 10)
        entries = allocate(day(), service)
        self.assertGreater(entries[0, 1, 8], 0)
        self.assertGreater(entries[1, 0, 17], 0)
        self.assertLessEqual(entries.sum(), 14)
        service.hourly[:, 8] = 0
        self.assertEqual(allocate(day(), service)[:, :, 8].sum(), 0)
        service.hourly[:] = 0
        self.assertEqual(allocate(day(), service).sum(), 0)


class Holdout(unittest.TestCase):
    def test_ticket_reader(self):
        dates = sample_days(2022)
        head = "JOUR;CODE_STIF_TRNS;CODE_STIF_RES;CODE_STIF_ARRET;LIBELLE_ARRET;LDA;CATEGORIE_TITRE;NB_VALD\n"
        clock = "CODE_STIF_TRNS;CODE_STIF_RES;CODE_STIF_ARRET;LIBELLE_ARRET;LDA;CAT_JOUR;TRNC_HORR_60;pourc_validations\n"
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "test.zip"
            with ZipFile(path, "w") as z:
                part = "100;110;32;BARBARA;70441;"
                z.writestr(
                    "S2_NB.txt",
                    head
                    + "".join(
                        f"{day};{part}a;12\n{day};{part}b;<5\n{day};810;811;32;BARBARA;70441;z;100\n"
                        for day in dates
                    ),
                )
                z.writestr(
                    "S2_PROFIL.txt",
                    clock
                    + part
                    + "JOHV;8H-9H;67,5\n"
                    + part
                    + "JOHV;9H-10H;32,5\n"
                    + part
                    + "SAHV;8H-9H;100\n",
                )
            rows = validations(path, 2022, identify)
            self.assertEqual(rows["M70441"]["actual"], 14.5)
            self.assertAlmostEqual(rows["M70441"]["hours"][8], 0.675)

    def test_blind_forecast_guard(self):
        self.assertNotIn("ferre-2022.zip", SOURCES)
        with self.assertRaises(ValueError):
            fit(None, None, None, {"M70441": {}}, None, None)
        with (
            tempfile.TemporaryDirectory() as tmp,
            patch("citysim.activity.score.fetch") as fetch,
        ):
            folder = Path(tmp)
            for name in ("forecast.json", "forecast.sha256"):
                shutil.copy(REFERENCE / name, folder / name)
            with (folder / "forecast.json").open("a") as f:
                f.write(" ")
            with self.assertRaises(ValueError):
                score(folder)
            fetch.assert_not_called()

    def test_audited_results(self):
        data = payload(REFERENCE)
        run = data["run"]
        self.assertEqual(set(run["stations"]), set(TARGETS))
        self.assertEqual(
            run["training"]["current"]["stations"],
            run["training"]["activity"]["stations"],
        )
        reports = data["result"]["scores"]
        self.assertAlmostEqual(reports["all"]["current"]["wape"], 0.3472664)
        self.assertAlmostEqual(reports["all"]["activity"]["wape"], 0.3453950)
        self.assertLess(
            reports["4"]["activity"]["wape"], reports["4"]["current"]["wape"]
        )
        self.assertGreater(
            reports["12"]["activity"]["wape"], reports["12"]["current"]["wape"]
        )
        self.assertEqual(reports["all"]["activity"]["inside"], {"80": 3, "95": 4})
        self.assertEqual(len(data["clock"]), 3)
        for i, group in enumerate(run["regions"]):
            np.testing.assert_allclose(
                np.sum(data["clock"][i], axis=0), group["population"], rtol=0, atol=0.06
            )
        records = data["result"]["observations"]
        records["M70441"]["days"].pop()
        with self.assertRaises(ValueError):
            compare(run, records)

    def test_export_and_untrusted_score(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / "study"
            shutil.copytree(REFERENCE, folder)
            export(folder, True)
            self.assertNotIn(
                "observations",
                (folder / "predictions.html")
                .read_text()
                .split('<script type="application/json"')[1]
                .split("</script>")[0],
            )
            self.assertNotIn("observed", (folder / "predictions.csv").read_text())
            outcome = folder / "outcomes.json"
            scores = json.loads(outcome.read_bytes())
            scores["scores"]["all"]["current"]["wape"] = 0
            outcome.write_text(json.dumps(scores))
            with self.assertRaises(ValueError):
                study(folder)
            self.assertIsNone(study(folder, True)["result"])
