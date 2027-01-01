#!/usr/bin/env python3
"""Turns a Lua hook off; its waiting retries are skipped. Needs an administrator's key."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("lua_hook_disable", __doc__, ["hookId"], [])
