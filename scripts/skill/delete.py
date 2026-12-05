#!/usr/bin/env python3
"""Delete a skill.

Calls the Knowledge Base MCP tool skill_delete. The skill's event history is
kept in the Knowledge Base.

Example:
    python scripts/skill/delete.py <skillId>

Prints the tool result as JSON.
The shared MCP client prints HTTP response status and body to stderr with the
API key redacted. On failure exits 1.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("skill_id", type=kb_mcp.uuid_argument, help="ID of the skill to delete")
    return parser.parse_args(argv)


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: kb_mcp.call_tool("skill_delete", {"skillId": arguments.skill_id}))
