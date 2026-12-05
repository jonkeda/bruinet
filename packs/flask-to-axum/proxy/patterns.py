"""How the proxy matches an address of a Flask app's route table: as Flask's rule writes it, and
by case, as Flask matches. The proxy itself is generic: `packs/_shared/proxy/proxy.py`, which
loads this file with `--patterns`, or takes `pattern` from a script that starts both apps.
"""

from __future__ import annotations

import re


def pattern(address: str) -> re.Pattern[str]:
    """A Flask rule as a pattern: `<int:id>` is digits, `<path:name>` is anything, `<name>` is
    one part of the path."""
    out = []
    for part in re.split(r"(<[^>]+>)", address):
        if part.startswith("<") and part.endswith(">"):
            kind = part[1:-1].split(":")[0] if ":" in part else "string"
            out.append({"int": r"\d+", "path": r".+"}.get(kind, r"[^/]+"))
        else:
            out.append(re.escape(part))
    return re.compile("".join(out) + r"\Z")
