#!/usr/bin/env python3
"""Lists the host actions you may run on the host machine, by name and short description."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("host_action_list", __doc__, [], [])
