#!/usr/bin/env python3
"""Gets the chat text of one memory in conversation order, without raw hook payloads."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("memory_conversation_get", __doc__, ["memoryId"], ["includeProgressComments", "limit", "offset"])
