#!/usr/bin/env python3
"""Full-text search over recorded tool calls, with the tool input and the tool output searched separately."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("memory_tool_call_search", __doc__, [], ["inputKeywords", "memoryId", "outputKeywords", "page", "pageSize", "payloadLength", "promptId", "threadId", "toolName"])
