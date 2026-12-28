# Play Tidehaven with an agent

On macOS run `Tools/PlayAgent.command` from the project root. It opens a windowed
player with `-liveControl`. Keep the game on the city map in Inspect mode. You can
switch to a terminal and the simulation will keep running. City actions appear as
short in-game notices. To watch the last 64 notifications and new ones as they arrive,
run `python3 Tools/Experiments/watch_city.py`. Stop the log with Ctrl+C.

The launcher prefers the packaged Build/Fusion-Agent player. After a source rebuild
you can start the new player directly with
`open -n Build/Fusion-Master/Tidehaven.app --args -liveControl`.
A regular launch keeps the existing live search and allows observations. Only
agent mode accepts game-changing commands, camera control and saving. The agent
player uses Agent.tide and Agent-auto.tide, separate from the ordinary Fusion saves.
Use the game's load menu to reopen the agent save. Use one agent player at a time
because agent instances share those two slots.

## Run AI Mayor inside the game

Use [PlayAgent.command](../PlayAgent.command) for the in-game dashboard. It passes the
Python interpreter and runner location to Unity. If an older agent player is already
open, close that window first. A direct launch with only `-liveControl` still supports
external MCP clients and Python. The dashboard requires uv and a signed-in `claude`
or `codex` CLI on PATH. The launcher looks in Homebrew, ~/.local/bin and nvm as well.

1. Choose Claude Code or Codex, then enter the objective. The default goal is to
   reduce traffic while keeping the monthly budget positive.
2. Select the permissions for this run.

   | Mode | Actions |
   | --- | --- |
   | Observe | Inspect, search, follow residents and move the camera |
   | Manage | Also adjust clock speed, policies, taxes and rail intervals |
   | Build | Also place buildings, roads and stations within a construction limit |

3. Select **Start AI Mayor** in Inspect mode. A run handles one goal for up to
   five minutes, including time paused. The chosen CLI uses its own login and
   model allowance. The provider receives the goal and any requested city data.
   The runner starts a dedicated local MCP server for this player. No global MCP
   registration is needed for the dashboard.
4. Compare traffic, drivers and monthly net against the starting values. Recent
   actions are game-confirmed tool calls. The closing sentence is the model's
   summary. Completed metrics stay frozen until the next run.

**Pause** holds new game actions. The simulation clock, model processing and
five-minute deadline can continue. **Stop** revokes the run's ability to act.
**Take over** also pauses the simulation, releases camera tracking and minimizes
the dashboard. Neither undoes committed changes. The build cap covers construction
only. Monthly expenses and positive cash flow are goals the agent must monitor.
The player enforces permissions on dashboard requests. Independent Python and
MCP clients retain their normal controls. Avoid concurrent controllers.

| Shortcut | Action |
| --- | --- |
| F6 | Toggle the dashboard |
| F7 | Start, pause or resume with the dashboard open |
| F8 | Take over an active run |
| F10 | Switch CLI before starting |
| F11 | Cycle permissions before starting |
| F12 | Edit the objective before starting. Escape leaves editing. |

On a Mac keyboard use Fn with the function keys if needed. The dashboard gives
the agent no save or clock-jump tools. Normal in-game autosaves can still occur.
For a local check run `python3 Tools/Experiments/test_mayor_runner.py`.

## Connect an agent

The server uses local stdio. The Python API needs Python 3.10+ with no pip packages.
The server needs uv, which installs the pinned MCP SDK on its first run. The agent
uses its own login. The game and server need no provider key. The model can receive
the simulated data returned by tools.

From the project root, register each client once if it doesn't already have tidehaven.

```sh
codex mcp add tidehaven -- "$(command -v uv)" run --script "$PWD/Tools/Experiments/tidehaven_mcp.py"
claude mcp add --scope local tidehaven -- "$(command -v uv)" run --script "$PWD/Tools/Experiments/tidehaven_mcp.py"
```

Start a new Codex session or run `claude` in this project. For an isolated Codex CLI
task run `Tools/CityCodex.command` and enter a goal. It uses the account default model and only the
Tidehaven MCP configuration, with shell and web tools disabled and automatic approval review.
The regular interactive clients may ask for tool approvals. To unregister, run `codex mcp remove tidehaven` and
`claude mcp remove tidehaven -s local`.

Try this prompt in either client.

> Use Tidehaven. Check status and rail lines. Pick the busiest active line.
> Show me one station, then shorten the interval by one minute if it's above
> three. Run at 3x for a while, check ridership again, pause and report the
> difference. If there are no active lines, preview a two-stop route and tell
> me the cost of the first stop before building anything.

For a citizen tour try this prompt.

> Find engineers eating at MacDo now. Follow the first match and run at 1x.
> If nobody matches, show me all the restaurants and leave the clock alone.

The server binds to the only agent player on first use. With several players call
`sessions` then `connect(pid)`. Reconnect after a restart. Clients share one
camera, search, clock and budget. Use one decision-maker at a time. Pausing stops
the clock but still allows actions. To revoke control close the agent player and
relaunch without the flag. Use `-noLiveSearch` to disable the entire bridge. Other
processes running under your Mac login can issue the same local requests.

## Python

Run `export PYTHONPATH="$PWD/Tools/Experiments"` from the project root.

```python
from citysim import LiveCity

game = LiveCity()
print(game.status()["stats"]["Traffic"])
report = game.search("engineers eating at macdo now")
if report["total"]:
    resident = report["results"][0]
    print(game.person(resident["id"]))
    game.camera.follow(resident["id"])
    game.resume()
```

| Python | MCP tool | Details |
|---|---|---|
| LiveCity.controllers(), LiveCity(pid=...) | sessions, connect | Select a player. Python prefers a single agent player when multiple windows exist. |
| status(), economy() | status, economy | Clock, budget, tax percentages, policies and city stats. Income, Expenses and Net are monthly rates. |
| events() | events | Recent notifications and today's venue schedule in minutes from midnight. |
| search(text), current(), clear() | search, current, clear | One shared live map filter. Python rows are capped at 100 by default, MCP at 15. Use limit up to 1000. |
| person(id), building(lot), area(lot, radius) | person, building, area | Search returns IDs and lots. Radius up to 10. Use owner to inspect a multi-tile building. |
| camera.focus(lot, distance), camera.follow(id) | focus, follow | Distance 50–12000. Follow 0, click, Escape or a new search stops tracking. |
| pause(), resume(), speed(multiplier) | speed | 0 pauses, 1 resumes, 3 and 8 accelerate. |
| advance(hours=1, minutes=15) | advance(minutes) | Jump up to 1440 minutes and pause. Use speed to see the intervening movement. |
| tax(percent), policy(name, enabled) | tax, policy | 0–20 whole percent replaces all six bands. Policies are transit_pass, outreach, filters and housing_aid. |
| rail.lines(), rail.headway(line, minutes) | rail_lines, headway | Lines 0–7. Use 3–30 minutes or 0 to suspend service. |
| build.station(x, y, line=0, preview=True) | station | Append one stop on a suitable road. Two stops start service. |
| build.place(kind, x, y, preview=True) | build | road, homes, shops, industry, park, power, water, school, clinic or parking. |
| save() | save | Write the dedicated manual agent save and rotate its backup. |

Coordinates are 0–511. A lot is x + 512 × y. Construction uses the game's current
design and placement rules. MCP defaults to preview. **Python builds immediately
unless you pass preview=True.** A preview checks the current quote without reserving
the site or funds. Recheck the receipt when committing. Each stop is a separate
purchase. The live API does not expose demolition, arbitrary code, file paths or
automatic rollback. On a timeout check status, events and the affected site before
retrying. The player polls about every 100 ms. An in-flight command can finish after
a client times out.

## Checks

Run from Tools/Experiments. Without environment variables only local checks run.
Set CITYSIM_AGENT_TEST_PID and CITYSIM_LIVE_TEST_PID to the PID of an isolated
Port Azure agent player to include MCP and map tests. The search test replaces the
active filter and stops camera tracking.

```sh
uv run --with mcp==1.30.0 python -m unittest -v test_live_search test_live_control
```
