#!/usr/bin/env python3
"""Replace a schedule's name, times and steps.

Calls the Knowledge Base MCP tool schedule_update. Needs an administrator's key, outside
any sandbox.

Everything is replaced, so save the output of schedule/get.py, edit it and send it
back. The project cannot change.

Example:
    python scripts/schedule/update.py <scheduleId> 3 nightly.json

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
    parser.add_argument("schedule_id", type=kb_mcp.uuid_argument, help="ID of the schedule")
    parser.add_argument("revision", type=int, help="current revision, from schedule/get.py")
    parser.add_argument("file", type=Path, help="JSON file with the schedule")
    return parser.parse_args(argv)


def update(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("schedule_update", {"scheduleId": args.schedule_id, "revision": args.revision,
                                                "schedule": kb_schedule.read_schedule(args.file)})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
