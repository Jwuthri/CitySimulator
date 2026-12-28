"""Observe and control the city in a running Tidehaven player on this Mac."""
from __future__ import annotations

import json
import math
import os
from pathlib import Path
import re
import time
import uuid

from .lab import SimulationError, _integer


def _sessions():
    root = Path.home() / ".citysim" / "live"
    for path in root.glob("*-*"):
        match = re.fullmatch(r"([1-9][0-9]{0,8})-[0-9a-f]{32}", path.name)
        if not match or path.is_symlink() or not path.is_dir():
            continue
        pid = int(match[1])
        try:
            info = path.stat()
            if info.st_uid != os.getuid() or info.st_mode & 0o077:
                continue
            os.kill(pid, 0)
        except OSError:
            continue
        yield pid, path


def _version(folder):
    try:
        return (folder / "version").read_text().strip()
    except OSError:
        return ""


def _lot(n):
    return _integer(n, 0, 512 * 512 - 1)


def _flag(value):
    if type(value) is not bool:
        raise ValueError("Expected True or False")
    return value


def _tile(x, y):
    return _integer(x, 0, 511) + 512 * _integer(y, 0, 511)


class LiveCity:
    """A single player session. No worker, snapshot, API key or server required."""

    @staticmethod
    def running() -> list[int]:
        """Return process IDs of live-search players owned by this user."""
        return sorted({pid for pid, _ in _sessions()})

    def __init__(self, pid: int | None = None, *, timeout: float = 10):
        if not math.isfinite(timeout) or timeout <= 0:
            raise ValueError("timeout must be a positive number of seconds")
        sessions = [(n, p) for n, p in _sessions() if pid is None or pid == n]
        if pid is None and len(sessions) > 1:
            controllers = [s for s in sessions if _version(s[1]) == "control-1"]
            if controllers:
                sessions = controllers
        if not sessions:
            raise SimulationError("No live city found. Open the live-search Tidehaven.app and wait for the map.")
        if len(sessions) > 1:
            raise SimulationError(f"Multiple cities running. Use LiveCity(pid=...) with one of {self.running()}")
        self.pid, self._folder = sessions[0]
        self.timeout = timeout
        self._mandate = None
        self.camera = Camera(self)
        self.rail = Rail(self)
        self.build = Builder(self)

    @staticmethod
    def controllers() -> list[int]:
        """Players launched with -liveControl."""
        return sorted(pid for pid, folder in _sessions() if _version(folder) == "control-1")

    def status(self) -> dict:
        """City clock, treasury, policies, rates, population, jobs, traffic and services."""
        return self._command("status")

    def economy(self) -> dict:
        """Financial and census report. Income, Expenses and Net are monthly rates."""
        return self._command("economy")

    def events(self) -> dict:
        """Today's venue schedule and up to 64 recent game notifications."""
        return self._command("events")

    def person(self, resident_id: int) -> dict:
        """Read a resident by ID, including activity, destination, home and workplace."""
        return self._command("person", id=_integer(resident_id, 1, 2147483647))

    def building(self, lot: int) -> dict:
        """Inspect a tile. The owner field gives the main address of a multi-tile building."""
        return self._command("building", tile=_lot(lot))

    def area(self, lot: int, radius: int = 3) -> dict:
        """Survey a square around a tile, clipped to the map."""
        return self._command("area", tile=_lot(lot), radius=_integer(radius, 0, 10))

    def speed(self, multiplier: int) -> dict:
        """Set the clock to 0 (paused), 1, 3 or 8 times normal."""
        if _integer(multiplier, 0, 8) not in (0, 1, 3, 8):
            raise ValueError("Expected 0, 1, 3 or 8")
        return self._command("speed", value=multiplier)

    def pause(self) -> dict:
        return self.speed(0)

    def resume(self) -> dict:
        return self.speed(1)

    def advance(self, hours: float = 0, *, minutes: int = 0) -> dict:
        """Skip 1 to 1440 whole city minutes and leave the clock paused."""
        if type(hours) not in (float, int) or not 0 <= hours <= 24:
            raise ValueError("Expected 0..24 hours")
        total = hours * 60 + _integer(minutes, 0, 1440)
        if int(total) != total:
            raise ValueError("Advance by whole minutes")
        return self._command("advance", value=_integer(int(total), 1, 1440))

    def tax(self, percent: int) -> dict:
        """Set all six tax bands to the same whole percentage, replacing offsets."""
        return self._command("tax", value=_integer(percent, 0, 20))

    def policy(self, name: str, enabled: bool) -> dict:
        """Toggle transit_pass, filters, outreach or housing_aid."""
        if name not in ("transit_pass", "filters", "outreach", "housing_aid"):
            raise ValueError("Unknown policy")
        return self._command("policy", option=name, value=int(_flag(enabled)))

    def save(self) -> dict:
        """Write the dedicated Agent.tide save and rotate its backup."""
        return self._command("save")

    def _command(self, action: str, **args) -> dict:
        if _version(self._folder) not in ("read-1", "control-1"):
            raise SimulationError("Open the new agent-enabled Tidehaven player and reconnect.")
        return self._send(action, 1, **args)

    def search(self, question: str, *, limit: int = 100) -> dict:
        """Set the player's active local filter. Every match is highlighted until cleared or replaced."""
        if (not isinstance(question, str) or not question.strip()
                or len(question.encode("utf-16-le")) > 512 or not question.isprintable()):
            raise ValueError("Enter a single line of 1 to 256 characters")
        return self._send("search", limit, question.strip())

    def current(self, *, limit: int = 100) -> dict:
        """Read the active filter and its matches at the current game time."""
        return self._send("current", limit)

    def clear(self) -> dict:
        """Clear the player's search box and pins."""
        return self._send("clear", 1)

    def _send(self, action: str, limit: int, question: str = "", **args) -> dict:
        if self._mandate:
            job = self._folder / (self._mandate + ".job")
            while job.with_suffix(".pause").exists() and job.exists():
                time.sleep(.1)
            if not job.exists():
                raise SimulationError("Mayor session ended")
            args["mandate"] = self._mandate
        deadline = time.monotonic() + self.timeout
        payload = dict(**args, action=action, question=question, limit=_integer(limit, 1, 1000),
                       expires=int((time.time() + self.timeout) * 1000))
        token = self._folder / uuid.uuid4().hex
        temp, request, reply = (token.with_suffix(s) for s in (".tmp", ".request", ".reply"))
        try:
            temp.write_text(json.dumps(payload, ensure_ascii=False), encoding="utf-8")
            temp.replace(request)
            while not reply.exists():
                if not self._folder.is_dir():
                    raise SimulationError("The game closed. Reconnect with LiveCity().")
                if time.monotonic() >= deadline:
                    raise SimulationError("Live request timed out. Check the city before retrying a change.")
                time.sleep(.025)
            result = json.loads(reply.read_text(encoding="utf-8-sig"))
            error = result.pop("error", "")
            if error:
                raise SimulationError(error)
            data = result.pop("data", None)
            if data:
                for key in ("results", "query", "total"):
                    result.pop(key, None)
                result.update(json.loads(data))
            return result
        except FileNotFoundError as exc:
            raise SimulationError("The game closed. Reconnect with LiveCity().") from exc
        finally:
            for path in (temp, request, reply):
                path.unlink(missing_ok=True)


class Camera:
    def __init__(self, city):
        self.city = city

    def follow(self, resident_id: int) -> dict:
        """Continuously track a resident. Use 0 to stop."""
        return self.city._command("follow", id=_integer(resident_id, 0, 2147483647))

    def focus(self, lot: int, distance: int = 180) -> dict:
        """Move to a lot. Smaller distance zooms in."""
        return self.city._command("focus", tile=_lot(lot), value=_integer(distance, 50, 12000))


class Rail:
    def __init__(self, city):
        self.city = city

    def lines(self) -> dict:
        """Inspect metro and regional lines, riders, stops, headways and service state."""
        return self.city._command("rail")

    def headway(self, line: int, minutes: int) -> dict:
        """Set 3..30 minutes between trains or 0 to pause service."""
        if _integer(minutes, 0, 30) in (1, 2):
            raise ValueError("Expected 0 or 3..30 minutes")
        return self.city._command("headway", line=_integer(line, 0, 7), value=minutes)


class Builder:
    def __init__(self, city):
        self.city = city

    def station(self, x: int, y: int, line: int = 0, *, preview: bool = False) -> dict:
        """Append a rail stop. Two stops start service. Preview checks alignment and price."""
        return self.city._command("station", line=_integer(line, 0, 7),
                                  tile=_tile(x, y), preview=_flag(preview))

    def place(self, kind: str, x: int, y: int, *, preview: bool = False) -> dict:
        """Place a building or road using the current game design and footprint."""
        if kind not in ("road", "homes", "shops", "offices", "industry", "park", "power",
                        "water", "school", "clinic", "parking"):
            raise ValueError("Unknown construction type")
        return self.city._command("build", option=kind, tile=_tile(x, y), preview=_flag(preview))
