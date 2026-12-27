"""No player required unless CITYSIM_LIVE_TEST_PID names an isolated test city."""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
from uuid import uuid4

from citysim import LiveCity, SimulationError


class Discovery(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name) / ".citysim" / "live"
        self.root.mkdir(parents=True)
        mock = patch.object(Path, "home", return_value=Path(folder.name))
        mock.start()
        self.addCleanup(mock.stop)

    def session(self, pid):
        path = self.root / f"{pid}-{uuid4().hex}"
        path.mkdir(mode=0o700)
        return path

    def test_select_player(self):
        with self.assertRaises(SimulationError):
            LiveCity()
        self.session(os.getpid())
        self.session(os.getppid())
        with self.assertRaisesRegex(SimulationError, "Multiple"):
            LiveCity()
        self.assertEqual(LiveCity(pid=os.getpid()).pid, os.getpid())

    def test_invalid_or_expired_request_never_left_in_inbox(self):
        folder = self.session(os.getpid())
        game = LiveCity(timeout=.05)
        for text in ("", " ", "a\nb", "x" * 257):
            with self.assertRaises(ValueError):
                game.search(text)
        with self.assertRaises(ValueError):
            game.current(limit=0)
        with self.assertRaisesRegex(SimulationError, "timed out"):
            game.search("macdo")
        self.assertEqual(list(folder.iterdir()), [])
        folder.rmdir()
        with self.assertRaisesRegex(SimulationError, "closed"):
            game.current()


@unittest.skipUnless(os.getenv("CITYSIM_LIVE_TEST_PID"), "Specify an isolated Port Azure player PID")
class MapSearch(unittest.TestCase):
    def test_map(self):
        game = LiveCity(pid=int(os.environ["CITYSIM_LIVE_TEST_PID"]))
        previous = game.current()["query"]
        self.addCleanup(game.search, previous) if previous else self.addCleanup(game.clear)
        shops = game.search("macdonald", limit=1)
        self.assertGreater(shops["total"], 1)
        self.assertEqual(len(shops["results"]), 1)
        self.assertEqual(shops["results"][0]["name"], "McDonald's")
        self.assertEqual(game.current()["total"], shops["total"])
        question = "find me all the ingénieurs eating at macdo now"
        data = game.search(question)
        self.assertEqual(data["query"], question)
        for person in data["results"]:
            self.assertEqual(person["job"], "Engineer")
            self.assertFalse(person["traveling"])
            self.assertTrue(person["activity"].startswith("Eating at McDonald"))
        with ThreadPoolExecutor(max_workers=3) as clients:
            hits = list(clients.map(game.search, ["#1", "engineers", "macdo"]))
        self.assertEqual([r["query"] for r in hits], ["#1", "engineers", "macdo"])
        self.assertEqual(hits[0]["results"][0]["id"], 1)
        game.clear()
        self.assertEqual(game.current()["total"], 0)


if __name__ == "__main__":
    unittest.main()
