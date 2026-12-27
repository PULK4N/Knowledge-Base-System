#!/usr/bin/env python3
"""Start a schedule now and keep its next time.

Calls the Knowledge Base MCP tool schedule_run_start. Needs an administrator's key, outside
any sandbox.

Refused while its previous run is still active.

Example:
    python scripts/schedule/run/start.py <scheduleId> 3

Prints the tool result as JSON. On failure prints the error to stderr and exits 1.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("schedule_id", type=kb_mcp.uuid_argument, help="ID of the schedule")
    parser.add_argument("revision", type=int, help="current revision, from schedule/get.py")
    return parser.parse_args(argv)


def start(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("schedule_run_start", {"scheduleId": args.schedule_id, "revision": args.revision})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: start(arguments))
