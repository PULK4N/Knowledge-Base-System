#!/usr/bin/env python3
"""Turn automatic loading of a skill reference on or off.

Calls the Knowledge Base MCP tool skill_reference_auto_load_update. A reference
that loads automatically is included whenever the skill is loaded.

Examples:
    python scripts/skill/reference/auto_load_update.py <skillId> references/setup.md --on
    python scripts/skill/reference/auto_load_update.py <skillId> references/setup.md --off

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
    parser.add_argument("skill_id", type=kb_mcp.uuid_argument, help="ID of the skill")
    parser.add_argument("relative_path", help="path of the reference as stored in the skill")
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--on", dest="load", action="store_true", help="load the reference with the skill")
    mode.add_argument("--off", dest="load", action="store_false", help="do not load the reference with the skill")
    return parser.parse_args(argv)


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: kb_mcp.call_tool(
        "skill_reference_auto_load_update",
        {"skillId": arguments.skill_id, "relativePath": arguments.relative_path, "loadAutomatically": arguments.load},
    ))
