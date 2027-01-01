#!/usr/bin/env python3
"""Lists the backend events a Lua hook can run on, by family with its versions. Needs an administrator's key."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("lua_hook_event_list", __doc__, [], ["search"])
