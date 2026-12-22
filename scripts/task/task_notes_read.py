#!/usr/bin/env python3
"""Read notes for a task or a branch. Requires KB_API_KEY and CODEX_THREAD_ID."""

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
    parser.add_argument("--include-descendants", action="store_true")
    args = parser.parse_args()
    kb_mcp.MCP_URL = os.environ.get("MCP_KNOWLEDGE_BASE_URL", kb_mcp.MCP_URL)
    return kb_mcp.call_tool("task_notes_read", {"taskId": args.task_id, "includeDescendants": args.include_descendants})


if __name__ == "__main__":
    kb_mcp.run(main)
