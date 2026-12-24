#!/usr/bin/env python3
"""Shared client that Knowledge Base scripts use to call MCP tools.

Every call is sent to the Knowledge Base MCP with the agent's KB_API_KEY and
carries the Claude Code or Codex session as sessionId, so the server links the
change to the chat that ran the script. Session lookup uses the first nonblank
value from CLAUDE_CODE_SESSION_ID, CODEX_THREAD_ID, then CODEX_SESSION_ID.

Reads that a script needs before writing, such as a skill's current fields, go
through rest_get with the same KB_API_KEY. Helpers for reading Markdown files
with frontmatter and for joining texts live here too, so scripts never import
from each other.

Scripts in subfolders import it with:

    sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents
                                if (p / "kb_mcp.py").is_file())))
    import kb_mcp
"""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
import textwrap
import urllib.error
import urllib.parse
import urllib.request
import uuid
from pathlib import Path
from typing import Callable, NoReturn

API_URL = (os.environ.get("KB_URL", "").strip() or "http://localhost:5231").rstrip("/")
MCP_URL = os.environ.get("MCP_KNOWLEDGE_BASE_URL", "").strip() or f"{API_URL}/mcp"
PROTOCOL_VERSION = "2025-06-18"
TIMEOUT_SECONDS = 60.0


class KbMcpError(Exception):
    """A failure the script reports in one line before exiting with code 1."""


def call_tool(tool: str, arguments: dict[str, object]) -> object:
    """Calls one Knowledge Base MCP tool and returns its parsed result.

    sessionId always comes from the first nonblank Claude Code or Codex session
    variable. Raises KbMcpError when settings are missing or the call fails.
    """
    api_key = _required_environment(
        "KB_API_KEY", "KB_API_KEY is not set."
    )
    session_id = _agent_session_id()
    client = _McpSession(api_key)
    try:
        client.initialize()
        result = client.request(
            "tools/call",
            {"name": tool, "arguments": {**arguments, "sessionId": session_id}},
        )
    finally:
        client.close()
    try:
        return _tool_result(tool, result)
    except KbMcpError as error:
        raise KbMcpError(str(error).replace(api_key, "[REDACTED]")) from None


def rest_get(path: str, timeout_seconds: float = TIMEOUT_SECONDS) -> object:
    """GETs a Knowledge Base REST path such as /api/skills/<id> with KB_API_KEY.

    Returns the parsed JSON. Raises KbMcpError on a missing key, an HTTP error
    (status and server message) or an unreachable API. timeout_seconds is for
    endpoints that block, such as the host action wait.
    """
    api_key = _required_environment("KB_API_KEY", "KB_API_KEY is not set.")
    request = urllib.request.Request(
        API_URL + path,
        headers={"Authorization": f"Bearer {api_key}", "Accept": "application/json"},
        method="GET",
    )
    try:
        with urllib.request.urlopen(request, timeout=timeout_seconds) as response:
            return json.loads(response.read().decode("utf-8"))
    except urllib.error.HTTPError as error:
        detail = error.read().decode("utf-8", errors="replace").strip()
        raise KbMcpError(
            f"Knowledge Base API answered HTTP {error.code} {error.reason} for GET {path}"
            + (f": {detail}" if detail else ".")
        ) from None
    except (urllib.error.URLError, OSError):
        raise KbMcpError(f"Knowledge Base API is not reachable at {API_URL}.") from None


def read_text(path: Path) -> str:
    """Reads a UTF-8 text file (a BOM is dropped) or raises KbMcpError."""
    try:
        return Path(path).read_text(encoding="utf-8-sig")
    except OSError as error:
        raise KbMcpError(f"Cannot read {path}: {error.strerror}") from None
    except UnicodeDecodeError:
        raise KbMcpError(f"Cannot read {path}: it is not UTF-8 text.") from None


def split_frontmatter(text: str) -> tuple[dict[str, str | list[str]], str]:
    """Splits Markdown into its flat YAML frontmatter and the body after it.

    Supports `key: value`, quoted values, inline lists (`[a, b]`), `- item`
    lists and `|`/`>` blocks. Text without frontmatter returns ({}, text).
    The body is returned with surrounding blank lines removed.
    """
    lines = text.splitlines()
    if not lines or lines[0].strip() != "---":
        return {}, text.strip()
    closing = next((i for i, line in enumerate(lines[1:], 1) if line.strip() == "---"), None)
    if closing is None:
        raise KbMcpError("The frontmatter is not closed with a '---' line.")
    return _parse_frontmatter(lines[1:closing]), "\n".join(lines[closing + 1:]).strip()


def read_policy_file(path: Path) -> tuple[str, str]:
    """Reads a policy file: the first `# ` line is the title, the rest is the description."""
    first_line, _, body = read_text(path).strip().partition("\n")
    if not first_line.startswith("# "):
        raise KbMcpError(f"The first line of {path} must be a '# ' title heading.")
    title, description = first_line[2:].strip(), body.strip()
    if not title or not description:
        raise KbMcpError(f"{path} needs a '# ' title line and a description below it.")
    return title, description


def path_segment(value: str) -> str:
    """Encodes a name such as a topic for use as one REST path segment."""
    return urllib.parse.quote(value, safe="")


def join_texts(first: str, second: str) -> str:
    """Joins two texts with exactly one blank line between them.

    Blank lines at the join are trimmed; an empty side gives just the other.
    """
    first, second = first.rstrip(), second.lstrip("\r\n")
    if not first.strip():
        return second
    if not second.strip():
        return first
    return f"{first}\n\n{second}"


def run(main: Callable[[], object]) -> NoReturn:
    """Runs a script's main: prints its result as JSON and exits 0, or prints
    the KbMcpError message to stderr and exits 1."""
    try:
        result = main()
    except KbMcpError as error:
        print(str(error), file=sys.stderr)
        raise SystemExit(1) from None
    print(json.dumps(result, ensure_ascii=False))
    raise SystemExit(0)


def uuid_argument(value: str) -> str:
    """argparse type for IDs: accepts any UUID spelling, returns it normalized."""
    try:
        return str(uuid.UUID(value))
    except ValueError as error:
        raise argparse.ArgumentTypeError(
            f"Invalid ID '{value}'. Expected a UUID."
        ) from error


def _parse_frontmatter(lines: list[str]) -> dict[str, str | list[str]]:
    metadata: dict[str, str | list[str]] = {}
    index = 0
    while index < len(lines):
        match = re.match(r"^([A-Za-z][A-Za-z0-9_-]*):(?:\s*(.*))?$", lines[index])
        index += 1
        if not match:
            continue
        key, raw = match.group(1), (match.group(2) or "").strip()
        nested: list[str] = []
        while index < len(lines) and (not lines[index] or lines[index][:1].isspace()):
            nested.append(lines[index])
            index += 1
        if raw[:1] in {"|", ">"}:
            block = textwrap.dedent("\n".join(nested)).strip()
            metadata[key] = " ".join(block.split()) if raw.startswith(">") else block
        elif not raw:
            metadata[key] = [
                _scalar(line.strip()[2:]) for line in nested if line.strip().startswith("- ")
            ]
        elif raw.startswith("[") and raw.endswith("]"):
            metadata[key] = [_scalar(item) for item in raw[1:-1].split(",") if item.strip()]
        else:
            metadata[key] = _scalar(raw)
    return metadata


def _scalar(value: str) -> str:
    value = value.strip()
    if len(value) >= 2 and value[0] == value[-1] == '"':
        try:
            return str(json.loads(value))
        except json.JSONDecodeError:
            return value[1:-1]
    if len(value) >= 2 and value[0] == value[-1] == "'":
        return value[1:-1].replace("''", "'")
    return value


def _required_environment(name: str, message: str) -> str:
    value = os.environ.get(name, "").strip()
    if not value:
        raise KbMcpError(message)
    return value


def _agent_session_id() -> str:
    for name in ("CLAUDE_CODE_SESSION_ID", "CODEX_THREAD_ID", "CODEX_SESSION_ID"):
        value = os.environ.get(name, "").strip()
        if value:
            return value
    raise KbMcpError(
        "No agent session ID is set; run the script from Claude Code or Codex "
        "(CLAUDE_CODE_SESSION_ID, CODEX_THREAD_ID, or CODEX_SESSION_ID)."
    )


def _tool_result(tool: str, result: object) -> object:
    if not isinstance(result, dict):
        raise KbMcpError(f"{tool}: unexpected MCP result: {result!r}")
    text = "\n".join(
        item.get("text", "")
        for item in result.get("content", [])
        if isinstance(item, dict) and item.get("type") == "text"
    )
    if result.get("isError"):
        raise KbMcpError(f"{tool} failed: {text}")
    if "structuredContent" in result:
        return result["structuredContent"]
    try:
        return json.loads(text)
    except json.JSONDecodeError:
        return text


class _McpSession:
    """One MCP session over streamable HTTP: handshake, requests, close."""

    def __init__(self, api_key: str) -> None:
        self._api_key = api_key
        self._session_header: str | None = None
        self._next_id = 1

    def initialize(self) -> None:
        self.request(
            "initialize",
            {
                "protocolVersion": PROTOCOL_VERSION,
                "capabilities": {},
                "clientInfo": {"name": "kb-scripts", "version": "1"},
            },
        )
        self._send({"jsonrpc": "2.0", "method": "notifications/initialized"})

    def request(self, method: str, params: dict[str, object]) -> object:
        request_id = self._next_id
        self._next_id += 1
        body = self._send(
            {"jsonrpc": "2.0", "id": request_id, "method": method, "params": params}
        )
        message = _response_for(request_id, body)
        if "error" in message:
            error = message["error"]
            detail = error.get("message") if isinstance(error, dict) else error
            raise KbMcpError(f"{method} failed: {detail}")
        return message.get("result")

    def close(self) -> None:
        if self._session_header is None:
            return
        request = urllib.request.Request(
            MCP_URL, headers=self._headers(), method="DELETE"
        )
        try:
            urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS).close()
        except (urllib.error.URLError, OSError):
            pass

    def _headers(self) -> dict[str, str]:
        headers = {
            "Authorization": f"Bearer {self._api_key}",
            "Content-Type": "application/json",
            "Accept": "application/json, text/event-stream",
        }
        if self._session_header is not None:
            headers["Mcp-Session-Id"] = self._session_header
        return headers

    def _send(self, payload: dict[str, object]) -> str:
        request = urllib.request.Request(
            MCP_URL,
            data=json.dumps(payload, ensure_ascii=False).encode("utf-8"),
            headers=self._headers(),
            method="POST",
        )
        try:
            with urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS) as response:
                session_header = response.headers.get("Mcp-Session-Id")
                if session_header:
                    self._session_header = session_header
                body = response.read().decode("utf-8")
                if os.environ.get("KB_MCP_DEBUG") == "1":
                    self._print_response(payload, response.status, body)
                return body
        except urllib.error.HTTPError as error:
            detail = error.read().decode("utf-8", errors="replace").strip()
            self._print_response(payload, error.code, detail)
            raise KbMcpError(
                self._redact(
                    f"Knowledge Base MCP answered HTTP {error.code} {error.reason}"
                    + (f": {detail}" if detail else ".")
                )
            ) from None
        except (urllib.error.URLError, OSError) as error:
            raise KbMcpError(
                self._redact(
                    f"Knowledge Base MCP is not reachable at {MCP_URL}. "
                    f"{type(error).__name__}: {error}"
                )
            ) from None

    def _redact(self, text: str) -> str:
        return text.replace(self._api_key, "[REDACTED]") if self._api_key else text

    def _print_response(self, payload: dict[str, object], status: int, body: str) -> None:
        print(
            self._redact(
                f"[KB MCP] {payload.get('method')} at {MCP_URL}: HTTP {status}\n"
                f"{body or '(empty body)'}"
            ),
            file=sys.stderr,
        )


def _response_for(request_id: int, body: str) -> dict[str, object]:
    """Finds the JSON-RPC answer to request_id in a JSON or SSE response body."""
    candidates: list[str] = []
    stripped = body.strip()
    if stripped.startswith("{") or stripped.startswith("["):
        candidates.append(stripped)
    else:
        candidates.extend(
            line[len("data:"):].strip()
            for line in body.splitlines()
            if line.startswith("data:")
        )
    for candidate in candidates:
        try:
            parsed = json.loads(candidate)
        except json.JSONDecodeError:
            continue
        for message in parsed if isinstance(parsed, list) else [parsed]:
            if isinstance(message, dict) and message.get("id") == request_id:
                return message
    raise KbMcpError(f"Knowledge Base MCP gave no answer to request {request_id}.")
