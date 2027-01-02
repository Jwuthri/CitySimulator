#!/usr/bin/env python3
"""Check the installed housing benchmarks, optionally rebuild both sources in memory."""
import json
import statistics
import sys
import unittest
from pathlib import Path

DATA = Path(__file__).resolve().parents[1] / 'Assets/StreamingAssets/Regions/ParisPrices.json'


class Prices(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.doc = json.loads(DATA.read_text(encoding='utf-8'))
        cls.areas = cls.doc['areas']

    def test_annual(self):
        d = self.doc
        self.assertEqual(d['year'], 2025)
        self.assertEqual([a['id'] for a in self.areas], list(range(1, 81)))
        self.assertEqual(sum(a['sales'] for a in self.areas), d['sales'])
        self.assertEqual((d['sales'], d['price'], d['reference']), (9633, 9722, 26))
        self.assertEqual(statistics.median(a['reference'] for a in self.areas), d['reference'])
        for a in self.areas:
            self.assertEqual(set(a), {'id', 'tile', 'name', 'reference', 'ceiling', 'price', 'sales'})
            self.assertTrue(10 < a['reference'] < a['ceiling'] < 65)
            self.assertAlmostEqual(a['ceiling'], 1.2*a['reference'], delta=.11)
            if a['sales'] < 20:
                self.assertEqual(a['price'], 0)
            else:
                self.assertTrue(1500 <= a['price'] <= 40000)
        self.assertEqual(sum(a['price'] == 0 for a in self.areas), 4)

    def test_geography(self):
        grid = bytearray()
        runs = self.doc['runs']
        self.assertEqual(len(runs) % 2, 0)
        for n, area in zip(runs[::2], runs[1::2]):
            self.assertTrue(0 < n <= 512*512 and 0 <= area <= 80)
            grid.extend(bytes([area])*n)
        self.assertEqual(len(grid), 512*512)
        self.assertEqual(len(grid)-grid.count(0), 244239)
        mapped = [a for a in self.areas if a['tile'] >= 0]
        self.assertEqual(len(mapped), 74)
        self.assertEqual(set(grid)-{0}, {a['id'] for a in mapped})
        for a in mapped:
            self.assertEqual(grid[a['tile']], a['id'])
        # Place Vendôme, independently located in the 16 m map.
        self.assertEqual(self.areas[grid[306*512+283]-1]['name'], 'Place-Vendôme')

    @unittest.skipUnless('--live' in sys.argv, 'pass --live for source and importer checks')
    def test_live(self):
        from Maps import paris_prices
        self.assertEqual(paris_prices.build(), self.doc)

    @unittest.skipUnless('--live' in sys.argv, 'pass --live for source and importer checks')
    def test_selection(self):
        from Maps import paris_prices
        from shapely import box
        header = ('id_mutation,date_mutation,nature_mutation,type_local,surface_reelle_bati,'
                  'valeur_fonciere,longitude,latitude\n')
        row = '{},2025-03-12,Vente,{},50,{},1,{}\n'
        raw = (header + row.format('A', 'Appartement', 500000, 1) +
               row.format('B', 'Appartement', 400000, 1) + row.format('B', 'Dépendance', 400000, 1) +
               row.format('C', 'Appartement', 500000, 3) + row.format('D', 'Appartement', 500, 1))
        sales, counts = paris_prices.read_sales(raw.encode(), [box(0, 0, 2, 2)])
        self.assertEqual(sales, [[10000.]])
        self.assertEqual(counts, {'2025-03': 1})


if __name__ == '__main__':
    unittest.main(argv=[sys.argv[0]], verbosity=2)
