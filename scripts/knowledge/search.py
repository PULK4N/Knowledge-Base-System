#!/usr/bin/env python3
"""Searches the complete knowledge base across memories, skills, feature information, plans, research discoveries, and conversation records."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("knowledge_search", __doc__, ["query", "keywords"], ["resultCount"])
