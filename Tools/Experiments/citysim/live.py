"""Control the map search in a running Tidehaven player on this Mac."""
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
        if not sessions:
            raise SimulationError("No live city found. Open the live-search Tidehaven.app and wait for the map.")
        if len(sessions) > 1:
            raise SimulationError(f"Multiple cities running. Use LiveCity(pid=...) with one of {self.running()}")
        self.pid, self._folder = sessions[0]
        self.timeout = timeout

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

    def _send(self, action: str, limit: int, question: str = "") -> dict:
        deadline = time.monotonic() + self.timeout
        payload = dict(action=action, question=question, limit=_integer(limit, 1, 1000),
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
                    raise SimulationError("Live search timed out. Check the player or increase timeout.")
                time.sleep(.025)
            result = json.loads(reply.read_text(encoding="utf-8-sig"))
            error = result.pop("error", "")
            if error:
                raise SimulationError(error)
            return result
        except FileNotFoundError as exc:
            raise SimulationError("The game closed. Reconnect with LiveCity().") from exc
        finally:
            for path in (temp, request, reply):
                path.unlink(missing_ok=True)
