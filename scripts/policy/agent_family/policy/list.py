#!/usr/bin/env python3
"""Returns the policies that apply only to one agent family as joined Markdown text."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[3]))
from kb_read import read


if __name__ == "__main__":
    read("policy_agent_family_policy_list", __doc__, ["agentFamilyName"], [])
