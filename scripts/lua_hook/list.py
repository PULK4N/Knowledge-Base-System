#!/usr/bin/env python3
"""Lists the Lua hooks that run on backend events, without their scripts, last changed first. Needs an administrator's key."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("lua_hook_list", __doc__, [], [])
