#!/usr/bin/env python3
"""Lists active features by name and ID."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("feature_list", __doc__, [], [])
