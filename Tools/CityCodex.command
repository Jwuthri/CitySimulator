#!/bin/bash
# Launch a game-only Codex session with the CLI's account default model.
set -euo pipefail
cd "$(dirname "$0")/.."
export PATH="$HOME/.local/bin:/opt/homebrew/bin:$PATH"
if ! command -v codex >/dev/null && [[ -s "$HOME/.nvm/nvm.sh" ]]; then
    set +u
    source "$HOME/.nvm/nvm.sh"
    set -u
fi
# Use separate config keys so no other servers or shell tools are needed.
uv_bin=$(command -v uv)
prompt="$*"
if [[ -z "$prompt" ]]; then
    echo "Describe one task for the agent city. Game tools use automatic approval review."
    read -r -p "Goal > " prompt
fi
[[ -n "$prompt" ]] || exit 0
exec codex exec --ephemeral --approve-for-me --ignore-user-config --disable shell_tool --disable unified_exec --disable apps \
    -c web_search=disabled -c "mcp_servers.tidehaven.command=\"$uv_bin\"" \
    -c "mcp_servers.tidehaven.args=[\"run\",\"--script\",\"$PWD/Tools/Experiments/tidehaven_mcp.py\"]" \
    "Use only the Tidehaven MCP tools for this game task. Check the current city first. $prompt" </dev/null
