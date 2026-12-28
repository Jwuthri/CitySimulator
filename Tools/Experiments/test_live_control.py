"""Local validation and optional MCP integration against an isolated agent player."""
import os
from pathlib import Path
import unittest
from unittest.mock import patch

from citysim import LiveCity
from watch_city import incoming


class Commands(unittest.TestCase):
    def setUp(self):
        sessions = patch("citysim.live._sessions", return_value=[(1, Path("/test"))])
        sessions.start()
        self.addCleanup(sessions.stop)
        self.game = LiveCity()
        mock = patch.object(self.game, "_command")
        self.send = mock.start()
        self.addCleanup(mock.stop)

    def test_bounds(self):
        g = self.game
        for method, args in [(g.person, (0,)), (g.camera.focus, (-1,)),
                             (g.advance, (24.5,)), (g.advance, (0,)), (g.speed, (2,)),
                             (g.tax, (True,)), (g.tax, (21,)), (g.policy, ("filters", 1)),
                             (g.rail.headway, (8, 4)), (g.rail.headway, (0, 1)),
                             (g.build.station, (512, 1)), (g.build.place, ("erase", 0, 0))]:
            with self.subTest(method=method, args=args), self.assertRaises(ValueError):
                method(*args)
        self.send.assert_not_called()

    def test_protocol(self):
        self.game.build.station(51, 58, line=2, preview=True)
        self.send.assert_called_with("station", line=2, tile=29747, preview=True)
        self.game.advance(hours=1.5)
        self.send.assert_called_with("advance", value=90)

    def test_log(self):
        self.assertEqual(incoming(["a", "b"], ["b", "c"]), ["c"])
        self.assertEqual(incoming(["a"], ["a", "a"]), ["a"])
        self.assertEqual(incoming(["a"], ["a"]), [])


@unittest.skipUnless(os.getenv("CITYSIM_AGENT_TEST_PID"), "Specify an isolated agent player")
class AgentServer(unittest.IsolatedAsyncioTestCase):
    async def test_stdio(self):
        from mcp import ClientSession, StdioServerParameters
        from mcp.client.stdio import stdio_client

        script = Path(__file__).with_name("tidehaven_mcp.py").resolve()
        params = StdioServerParameters(command="uv", args=["run", "--script", str(script)])
        pid = int(os.environ["CITYSIM_AGENT_TEST_PID"])
        async with stdio_client(params) as streams, ClientSession(*streams) as client:
            await client.initialize()
            names = {tool.name for tool in (await client.list_tools()).tools}
            self.assertTrue({"status", "search", "build", "headway", "save"} <= names)
            for name, args in [("connect", {"pid": pid}), ("status", {}), ("current", {}),
                               ("rail_lines", {}), ("events", {}), ("area", {"lot": 0})]:
                result = await client.call_tool(name, args)
                self.assertFalse(result.isError, result.content)
                self.assertIn("city", result.structuredContent)
            self.assertTrue((await client.call_tool("tax", {"percent": 21})).isError)
            self.assertTrue((await client.call_tool("person", {"resident_id": 2147483647})).isError)


if __name__ == "__main__":
    unittest.main()
