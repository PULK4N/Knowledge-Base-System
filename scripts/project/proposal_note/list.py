#!/usr/bin/env python3
"""Lists a project's proposal notes, newest first: ideas written down to implement later."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("project_proposal_note_list", __doc__, ["projectId"], [])
