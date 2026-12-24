#!/usr/bin/env python3
"""Gets one skill reference as Markdown text by skill ID and exact relative path."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("skill_reference_get", __doc__, ["skillId", "relativePath"], ["orderNumber"])
