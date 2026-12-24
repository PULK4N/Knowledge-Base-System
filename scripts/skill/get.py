#!/usr/bin/env python3
"""Gets a skill by ID as joined Markdown text."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("skill_get", __doc__, ["skillId"], ["orderNumber"])
