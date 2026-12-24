#!/usr/bin/env python3
"""Finds chat memories that were active within a time range, newest activity first."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("memory_search_by_time", __doc__, [], ["from", "model", "page", "pageSize", "to"])
