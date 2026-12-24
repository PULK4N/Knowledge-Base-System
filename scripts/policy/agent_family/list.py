#!/usr/bin/env python3
"""Lists all agent families, such as claude and codex, with their descriptions and policy counts."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("policy_agent_family_list", __doc__, [], [])
