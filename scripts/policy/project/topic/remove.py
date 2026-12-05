#!/usr/bin/env python3
"""Unlink a policy topic from a project.

Calls the Knowledge Base MCP tool policy_project_topic_remove. The topic's
policies apply to the project while it is linked.

Example:
    python scripts/policy/project/topic/remove.py <projectId> ".NET development"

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
    parser.add_argument("project_id", type=kb_mcp.uuid_argument, help="ID of the project")
    parser.add_argument("topic_name", help="name of the topic")
    return parser.parse_args(argv)


def remove(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("policy_project_topic_remove", {"projectId": args.project_id, "topicName": args.topic_name})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: remove(arguments))
