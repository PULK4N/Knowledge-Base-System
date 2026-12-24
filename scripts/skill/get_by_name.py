#!/usr/bin/env python3
"""Gets an active skill by its exact case-insensitive name as joined Markdown text."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("skill_get_by_name", __doc__, ["name"], [])
