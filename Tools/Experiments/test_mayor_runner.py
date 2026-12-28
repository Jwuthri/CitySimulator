"""Checks for the dashboard runner. No model calls or running game required."""
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
from uuid import uuid4

import mayor_runner
from citysim import LiveCity, SimulationError


class Dashboard(unittest.TestCase):
    @patch("mayor_runner.binary", side_effect=lambda name: name)
    def test_client_tools(self, _):
        token = uuid4().hex
        for provider in ("Claude Code", "Codex"):
            for access in ("Observe", "Manage", "Build"):
                job = dict(token=token, provider=provider, goal="Check traffic", access=access, budget=1000)
                args = mayor_runner.command(job, 123)
                if provider == "Codex":
                    flags = dict(arg.split("=", 1) for arg in args if arg.startswith("mcp_servers."))
                    tools = json.loads(flags["mcp_servers.tidehaven.enabled_tools"])
                    server = json.loads(flags["mcp_servers.tidehaven.args"])
                else:
                    tools = [name.split("__")[-1] for name in args[args.index("--allowedTools")+1].split(",")]
                    server = json.loads(args[args.index("--mcp-config")+1])["mcpServers"]["tidehaven"]["args"]
                self.assertEqual(server[-3:], ["--mayor", "123", token])
                self.assertEqual("station" in tools, access == "Build")
                self.assertEqual("tax" in tools, access != "Observe")
                self.assertFalse({"save", "advance", "connect"}.intersection(tools))

    def test_stale_and_paused(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            with patch("citysim.live._sessions", return_value=[(123, root)]):
                game = LiveCity(pid=123)
            token = game._mandate = uuid4().hex
            job = root / (token + ".job")
            job.touch()
            job.with_suffix(".pause").touch()
            with patch("time.sleep", side_effect=lambda _: job.unlink()) as wait:
                with self.assertRaisesRegex(SimulationError, "ended"):
                    game.search("engineers")
                wait.assert_called_once()
            self.assertFalse(list(root.glob("*.request")))


if __name__ == "__main__":
    unittest.main()
