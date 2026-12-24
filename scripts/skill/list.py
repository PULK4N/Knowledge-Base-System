#!/usr/bin/env python3
"""Lists active skills by name and ID so a skill can be selected before calling other skill tools."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("skill_list", __doc__, [], [])
