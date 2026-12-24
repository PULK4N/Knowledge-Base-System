#!/usr/bin/env python3
"""Returns every general policy that applies to every project and chat as joined Markdown text."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("policy_general_list", __doc__, [], [])
