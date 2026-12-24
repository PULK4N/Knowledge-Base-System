#!/usr/bin/env python3
"""Gets multiple feature records with their content in one call by feature ID and record IDs."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_record_get", __doc__, ["featureId", "recordIds"], ["orderNumber"])
