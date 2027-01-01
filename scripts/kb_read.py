"""Offline argument handling for the Knowledge Base read scripts."""

from __future__ import annotations

import argparse
import os
import re

import kb_mcp

NUMBERS = {"limit", "offset", "maxTokens", "orderNumber", "page", "pageSize", "payloadLength", "resultCount"}
HELP = {
    "query": "a meaningful sentence for semantic search",
    "keywords": "a few distinctive words that must all occur; if semantic search is turned off, texts with only some of them follow",
    "relativePath": "exact reference path within the skill",
    "orderNumber": "historical event number (default latest)",
    "planId": "limit to one plan",
    "from": "start timestamp in ISO 8601 format",
    "to": "end timestamp in ISO 8601 format",
    "model": "exact model name",
    "type": "record type",
    "includeProgressComments": "include progress messages in the response",
}


def arguments(tool: str, description: str, required: list[str], optional: list[str]) -> dict:
    parser = argparse.ArgumentParser(description=description, argument_default=argparse.SUPPRESS)
    for field in required + optional:
        label = re.sub(r"[A-Z]", lambda match: "-" + match[0].lower(), field)
        options = {"help": HELP.get(field, label.replace("-", " "))}
        if field.endswith(("Id", "Ids")):
            options["type"] = kb_mcp.uuid_argument
        if field.endswith(("Ids", "Keywords")) or field == "keywords":
            options["nargs"] = "+"
        if field in NUMBERS:
            options["type"] = int
        if field == "includeProgressComments":
            options["action"] = "store_true"
        if field in required:
            parser.add_argument(field, **options)
        else:
            parser.add_argument("--" + label, dest=field, **options)
    values = vars(parser.parse_args())
    if tool in ("host_action_list", "host_action_get"):
        values["repositoryPath"] = os.environ.get("KB_REPOSITORY_PATH", "").strip() or os.getcwd()
    return values


def read(tool: str, description: str, required: list[str], optional: list[str]) -> None:
    values = arguments(tool, description, required, optional)
    kb_mcp.run(lambda: kb_mcp.call_tool(tool, values))
