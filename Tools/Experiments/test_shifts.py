import json
import unittest

import numpy as np

from citysim import years
from citysim.shifts import REFERENCE, followup, forecast, market, tickets
from citysim.shifts.report import combined


class DemandTest(unittest.TestCase):
    def test_market_balance(self):
        x = np.ones((2, 3))
        before = x, x, x
        for after, local in [
            (before, x),
            ((2 * x, x, x), x),
            ((x, 2 * x, x), x),
            (before, x * 1.2),
        ]:
            ratios, flows = market.switch(before, after, x, local)
            self.assertAlmostEqual(sum(flows.values()), ratios["development"])
        self.assertAlmostEqual(flows["local"], 0.2)
        self.assertAlmostEqual(market.switch(before, before, x, x)[0]["development"], 0)
        self.assertLess(
            market.switch(before, (x, 2 * x, x), x, x)[0]["substitution"], 0
        )
        self.assertGreater(
            market.switch(before, (2 * x, x, x), x, x)[1]["generated"], 0
        )

    def test_missing_weekday(self):
        data = {d.isoformat(): 8 for d in tickets.dates("202603")}
        self.assertEqual(tickets.average("202603", data), 8)
        for d in tickets.dates("202603"):
            if not d.weekday():
                del data[d.isoformat()]
        self.assertIsNone(tickets.average("202603", data))

    def test_frozen_samples(self):
        data = combined(REFERENCE, False)
        seen = {
            r["group"]
            for r in json.loads((years.REFERENCE / "forecast.json").read_bytes())[
                "rows"
            ]
        }
        for batch, model, n, error in [
            (data, forecast, 20, 37.33),
            (data["branches"], followup, 26, 52.24),
        ]:
            self.assertEqual(model.code(), batch["run"]["code"])
            for r in batch["run"]["rows"]:
                self.assertNotIn(r["group"], seen)
                seen.add(r["group"])
                if r.get("pred"):
                    self.assertAlmostEqual(
                        sum(r["flows"].values()), r["pred"]["development"]
                    )
            stats = batch["results"]["groups"]["primary"]
            self.assertEqual(stats["n"], n)
            self.assertAlmostEqual(stats["mae"]["development"] * 100, error, places=2)
        self.assertAlmostEqual(stats["mae"]["developmentFit"] * 100, 48.23, places=2)

    def test_blind(self):
        data = combined(REFERENCE, True)
        for batch in (data, data["branches"]):
            self.assertIsNone(batch["results"])
