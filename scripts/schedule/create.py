#!/usr/bin/env python3
"""Create a schedule that starts agents and scripts at set times.

Calls the Knowledge Base MCP tool schedule_create. Needs an administrator's key, outside
any sandbox.

Example:
    python scripts/schedule/create.py nightly.json

Prints the tool result as JSON. On failure prints the error to stderr and exits 1.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402
import kb_schedule  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__ + "\n" + kb_schedule.FILE_FORMAT, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("file", type=Path, help="JSON file with the schedule")
    return parser.parse_args(argv)


def create(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("schedule_create", {"schedule": kb_schedule.read_schedule(args.file)})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: create(arguments))
