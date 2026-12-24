#!/usr/bin/env python3
"""Searches chat memories."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("memory_search", __doc__, ["query", "keywords"], ["from", "maxTokens", "model", "to"])
