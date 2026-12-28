"""Run one dashboard goal with a dedicated CLI and a city-bound MCP server."""
import json
import os
from pathlib import Path
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time

SERVER = Path(__file__).with_name("tidehaven_mcp.py").resolve()
OBSERVE = "status economy events search current clear person building area focus follow rail_lines".split()
MANAGE = OBSERVE + "speed tax policy headway".split()
TOOLS = {"Observe": OBSERVE, "Manage": MANAGE, "Build": MANAGE + ["station", "build"]}


def binary(name):
    path = shutil.which(name)
    if not path:
        raise RuntimeError(f"Install {name} and reopen the agent launcher.")
    return path


def command(job, pid):
    allowed = TOOLS[job["access"]]
    config = {"command": binary("uv"), "args": ["run", "--script", str(SERVER),
              "--mayor", str(pid), job["token"]]}
    prompt = (
        "Play one short turn as mayor in the visible Tidehaven game. Use only Tidehaven MCP. "
        "Start with status. " + job["access"] + " permissions. Tools: " + ", ".join(allowed) +
        f". Total construction limit ${job['budget']}. Inspect sites, focus the camera before "
        "each site-specific intervention, preview construction, then commit only within budget. "
        "For citywide policy keep the original camera. Never assume the map center is populated. "
        "Clear empty searches. Keep cash and "
        "monthly Net positive. Verify measured outcomes using status. Avoid changing taxes unless "
        "explicitly requested. Finish in under 3 minutes. Return one plain sentence of at most "
        "85 characters summarizing measured changes. Player goal: " + job["goal"])
    if job["provider"] == "Claude Code":
        return [binary("claude"), "-p", "--no-session-persistence", "--tools", "",
                "--strict-mcp-config", "--mcp-config", json.dumps({"mcpServers": {"tidehaven": config}}),
                "--allowedTools", ",".join("mcp__tidehaven__"+tool for tool in allowed), "--", prompt]
    if job["provider"] != "Codex":
        raise ValueError("Unknown provider")
    args = [binary("codex"), "exec", "--ephemeral", "--approve-for-me", "--ignore-user-config",
            "--skip-git-repo-check", "--disable", "shell_tool", "--disable", "unified_exec",
            "--disable", "apps", "-c", "web_search=disabled"]
    for key, value in dict(config, enabled_tools=allowed).items():
        args.extend(["-c", f"mcp_servers.tidehaven.{key}={json.dumps(value)}"])
    return args + [prompt]


def run(inbox, token):
    if not re.fullmatch("[a-f0-9]{32}", token):
        raise ValueError("Invalid job ID")
    job_file = inbox / (token + ".job")
    job = json.loads(job_file.read_text(encoding="utf-8-sig"))
    if job["token"] != token:
        raise ValueError("Job mismatch")
    pid = int(inbox.name.split("-")[0])
    args = command(job, pid)
    # Keep other project hooks, user files and CLI output out of the player's log.
    with tempfile.TemporaryDirectory() as cwd, tempfile.TemporaryFile() as output:
        proc = subprocess.Popen(args, cwd=cwd, start_new_session=True, stdin=subprocess.DEVNULL,
                                stdout=output, stderr=subprocess.DEVNULL)
        try:
            start = time.monotonic()
            while proc.poll() is None:
                if not job_file.exists():
                    return None
                if time.monotonic() - start > 300:
                    raise RuntimeError("Five-minute run limit reached.")
                time.sleep(.15)
        finally:
            if proc.poll() is None:
                os.killpg(proc.pid, signal.SIGTERM)
                try:
                    proc.wait(timeout=2)
                except subprocess.TimeoutExpired:
                    os.killpg(proc.pid, signal.SIGKILL)
                    proc.wait()
        if proc.returncode:
            raise RuntimeError(f"{job['provider']} exited ({proc.returncode}). Check CLI login and usage limits.")
        output.seek(0)
        return " ".join(output.read(8000).decode("utf-8", "replace").split())[:240]


if __name__ == "__main__":
    folder = Path(os.environ["TIDEHAVEN_INBOX"])
    token = sys.argv[1]
    try:
        result = {"ok": True, "summary": run(folder, token)}
    except (RuntimeError, OSError, ValueError) as exc:
        result = {"ok": False, "summary": str(exc)[:160]}
    if (folder / (token + ".job")).exists():
        (folder / (token + ".done")).write_text(json.dumps(result))
