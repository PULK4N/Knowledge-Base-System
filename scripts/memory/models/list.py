#!/usr/bin/env python3
"""Lists the model names recorded on chat memory prompts, for the model filter of memory_search and memory_search_by_time."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("memory_models_list", __doc__, [], [])
