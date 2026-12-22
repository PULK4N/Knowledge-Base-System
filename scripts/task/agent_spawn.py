#!/usr/bin/env python3
"""Delegate a batch of tasks from the active Codex session. Requires KB_API_KEY and CODEX_THREAD_ID."""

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
