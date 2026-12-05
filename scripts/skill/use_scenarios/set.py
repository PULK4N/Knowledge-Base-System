#!/usr/bin/env python3
"""Replace a skill's use scenarios: the short lines naming the kinds of work it applies to.

Calls the Knowledge Base MCP tool skill_use_scenarios_set. The scenarios given
replace the whole list, in the order given. Pass --clear to remove them all.

Examples:
    python scripts/skill/use_scenarios/set.py <skillId> "Writing Angular code" "Reviewing Angular code"
    python scripts/skill/use_scenarios/set.py <skillId> --clear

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
    parser.add_argument("skill_id", type=kb_mcp.uuid_argument, help="ID of the skill to change")
    parser.add_argument("scenarios", nargs="*", help="the new scenarios, in order")
    parser.add_argument("--clear", action="store_true", help="remove all scenarios")
    args = parser.parse_args(argv)
    if args.clear == bool(args.scenarios):
        parser.error("pass either scenarios or --clear")
    return args


if __name__ == "__main__":
    arguments = parse_args()
    scenarios = [scenario.strip() for scenario in arguments.scenarios if scenario.strip()]
    kb_mcp.run(lambda: kb_mcp.call_tool("skill_use_scenarios_set", {"skillId": arguments.skill_id, "scenarios": scenarios}))
