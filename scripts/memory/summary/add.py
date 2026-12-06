#!/usr/bin/env python3
"""Add or replace the summary of the current chat's memory from a UTF-8 Markdown file.

Calls the Knowledge Base MCP tool memory_summary_add. The file is sent
unchanged. Each --entity links a Knowledge Base entity created or updated in
this chat, as TYPE:ID with TYPE one of Feature, Skill, FeaturePlan,
FeatureResearchDiscovery, FeatureRecord, FeatureReviewNote, SkillAttachment,
Project or Policy. Linked entities add up across summaries.

Example:
    python scripts/memory/summary/add.py summary.md --entity Feature:<featureId> --entity Skill:<skillId>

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

ENTITY_TYPES = [
    "Feature", "Skill", "FeaturePlan", "FeatureResearchDiscovery", "FeatureRecord",
    "FeatureReviewNote", "SkillAttachment", "Project", "Policy",
]


def entity(value: str) -> dict[str, str]:
    kind, _, identifier = value.partition(":")
    if kind not in ENTITY_TYPES:
        raise argparse.ArgumentTypeError(f"type must be one of {', '.join(ENTITY_TYPES)}, got '{kind}'")
    return {"type": kind, "id": kb_mcp.uuid_argument(identifier)}


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("summary_file", type=Path, help="UTF-8 Markdown file with the summary")
    parser.add_argument("--entity", dest="entities", type=entity, action="append", default=[], metavar="TYPE:ID",
                        help="entity created or updated in this chat; repeat for more")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("memory_summary_add", {
        "summary": kb_mcp.read_text(args.summary_file), "relatedEntities": args.entities,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
