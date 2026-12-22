#!/usr/bin/env python3
"""Reopen a finished direct child. Requires KB_API_KEY and CODEX_THREAD_ID."""

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kb_mcp


def main() -> object:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("task_id", type=kb_mcp.uuid_argument)
    parser.add_argument("message")
    args = parser.parse_args()
    kb_mcp.MCP_URL = os.environ.get("MCP_KNOWLEDGE_BASE_URL", kb_mcp.MCP_URL)
    return kb_mcp.call_tool("agent_send", {"taskId": args.task_id, "message": args.message})


if __name__ == "__main__":
    kb_mcp.run(main)
