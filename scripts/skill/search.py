#!/usr/bin/env python3
"""Searches active skill content and references."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("skill_search", __doc__, ["query", "keywords"], ["resultCount"])
