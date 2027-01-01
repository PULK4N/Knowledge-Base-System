#!/usr/bin/env python3
"""Delegate tasks to agents, by agent username and prompt, from the active Codex session.

Put every task that can run in parallel into one call: a successful call stops your turn, so you cannot
spawn more agents until a result arrives. Each task starts its own session and they all run at the same
time. Each result arrives as a separate message that lists the tasks still running.
"""

from __future__ import annotations

import argparse
import json
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kb_mcp


def main() -> object:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("tasks", type=Path, help="JSON file containing a list of agent and prompt pairs")
    args = parser.parse_args()
    kb_mcp.MCP_URL = os.environ.get("MCP_KNOWLEDGE_BASE_URL", kb_mcp.MCP_URL)
    return kb_mcp.call_tool("agent_spawn", {"tasks": json.loads(args.tasks.read_text(encoding="utf-8"))})


if __name__ == "__main__":
    kb_mcp.run(main)
