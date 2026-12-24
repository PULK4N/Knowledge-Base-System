#!/usr/bin/env python3
"""Gets a project's sandbox setup: auto-create switch, repository paths, host actions with their Lua scripts and argument schemas, sandboxes, and the project permissions an action can require."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("project_sandbox_get", __doc__, ["projectId"], [])
