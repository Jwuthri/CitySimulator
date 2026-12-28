# /// script
# requires-python = ">=3.11"
# dependencies = ["mcp==1.30.0"]
# ///
"""Local stdio MCP tools. Run with uv run --script tidehaven_mcp.py."""
import sys
from typing import Any, Literal

from mcp.server.fastmcp import FastMCP
from mcp.types import ToolAnnotations

from citysim import LiveCity, SimulationError

server = FastMCP("Tidehaven", instructions=(
    "Control the visible city on this Mac. Start with status. Coordinates are 0..511, "
    "lot = x + 512*y. Preview construction before committing. Verify outcomes and "
    "leave time for the player to watch. Never retry a timed-out change blindly."
))
read_only = ToolAnnotations(readOnlyHint=True, openWorldHint=False)
_session = None
_dashboard = False


def game() -> LiveCity:
    global _session
    if _session is None:
        pids = LiveCity.controllers()
        if len(pids) != 1:
            raise SimulationError(f"Expected one -liveControl player. Found {pids}. Use connect(pid).")
        _session = LiveCity(pids[0], timeout=30)
    return _session


@server.tool(annotations=read_only)
def sessions() -> list[int]:
    """List running game process IDs that opted into agent control."""
    return LiveCity.controllers()


@server.tool()
def connect(pid: int) -> dict[str, Any]:
    """Select a running agent player, or reconnect after restarting it."""
    global _session
    if _dashboard:
        raise SimulationError("A dashboard session cannot change players.")
    if pid not in LiveCity.controllers():
        raise SimulationError("Choose a PID returned by sessions.")
    candidate = LiveCity(pid, timeout=30)
    result = candidate.status()
    _session = candidate
    return result


@server.tool(annotations=read_only)
def status() -> dict[str, Any]:
    """Read clock, population, traffic, amenities, demand, economy, policies and tax bands."""
    return game().status()


@server.tool(annotations=read_only)
def economy() -> dict[str, Any]:
    """Read money, debt, six tax percentages, monthly income, expenses and net balance."""
    return game().economy()


@server.tool(annotations=read_only)
def events() -> dict[str, Any]:
    """Read recent notifications, agent actions and today's venue schedule."""
    return game().events()


@server.tool()
def search(query: str, limit: int = 15) -> dict[str, Any]:
    """Replace the map highlights with a live search by name, #ID, job, building or activity.
    Try 'engineers eating at macdo now'. Limit 1..1000 affects returned rows only.
    """
    return game().search(query, limit=limit)


@server.tool(annotations=read_only)
def current(limit: int = 15) -> dict[str, Any]:
    """Refresh the active search results without changing the filter."""
    return game().current(limit=limit)


@server.tool()
def clear() -> dict[str, Any]:
    """Clear map highlights and stop camera tracking."""
    return game().clear()


@server.tool(annotations=read_only)
def person(resident_id: int) -> dict[str, Any]:
    """Inspect a resident, their home, work, health, commute and current activity."""
    return game().person(resident_id)


@server.tool(annotations=read_only)
def building(lot: int) -> dict[str, Any]:
    """Inspect one tile. For multi-tile buildings inspect the owner lot too."""
    return game().building(lot)


@server.tool(annotations=read_only)
def area(lot: int, radius: int = 2) -> dict[str, Any]:
    """Survey nearby tiles, land, road traffic, station candidates and utilities. Radius 0..10."""
    return game().area(lot, radius)


@server.tool()
def focus(lot: int, distance: int = 180) -> dict[str, Any]:
    """Move the visible camera to a tile. Distance 50..12000, smaller zooms in."""
    return game().camera.focus(lot, distance)


@server.tool()
def follow(resident_id: int) -> dict[str, Any]:
    """Track a resident on screen. Pass 0 to release the camera."""
    return game().camera.follow(resident_id)


@server.tool()
def speed(multiplier: Literal[0, 1, 3, 8]) -> dict[str, Any]:
    """Pause with 0, resume with 1, or accelerate the simulation with 3 or 8."""
    return game().speed(multiplier)


@server.tool()
def advance(minutes: int) -> dict[str, Any]:
    """Jump forward 1..1440 city minutes and pause. Use speed for continuous playback."""
    return game().advance(minutes=minutes)


@server.tool()
def tax(percent: int) -> dict[str, Any]:
    """Replace all six tax bands with one whole percentage 0..20."""
    return game().tax(percent)


@server.tool()
def policy(name: Literal["transit_pass", "filters", "housing_aid", "outreach"], enabled: bool) -> dict[str, Any]:
    """Turn one city policy on or off."""
    return game().policy(name, enabled)


@server.tool(annotations=read_only)
def rail_lines() -> dict[str, Any]:
    """Inspect metro and regional line IDs, stops, service intervals and ridership."""
    return game().rail.lines()


@server.tool()
def headway(line: int, minutes: int) -> dict[str, Any]:
    """Set an existing rail service interval to 3..30 minutes, or 0 to suspend it."""
    return game().rail.headway(line, minutes)


@server.tool()
def station(line: int, x: int, y: int, preview: bool = True) -> dict[str, Any]:
    """Preview a rail stop on a road. Set preview=false to pay and append. Two stops start a line."""
    return game().build.station(x, y, line, preview=preview)


@server.tool()
def build(kind: Literal["road", "homes", "shops", "offices", "industry", "park", "power", "water",
                        "school", "clinic", "parking"], x: int, y: int, preview: bool = True) -> dict[str, Any]:
    """Check a site and price. Set preview=false to pay and build with the current design."""
    return game().build.place(kind, x, y, preview=preview)


@server.tool()
def save() -> dict[str, Any]:
    """Save to the agent player's Agent.tide slot, rotating its previous backup."""
    return game().save()


if __name__ == "__main__":
    if len(sys.argv) > 1:
        import re
        if len(sys.argv) != 4 or sys.argv[1] != "--mayor" or not re.fullmatch("[0-9a-f]{32}", sys.argv[3]):
            raise SystemExit("Invalid dashboard arguments")
        _dashboard = True
        _session = LiveCity(pid=int(sys.argv[2]), timeout=30)
        _session._mandate = sys.argv[3]
    server.run(transport="stdio")
