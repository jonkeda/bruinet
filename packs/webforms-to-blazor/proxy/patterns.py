"""How the proxy matches an address of a Web Forms app's route table: as ASP.NET's routing writes
it, and without regard to case, as IIS and ASP.NET match a path. The proxy itself is generic:
`packs/_shared/proxy/proxy.py`, which loads this file with `--patterns`, or takes `pattern` from
a script that starts both apps.
"""

from __future__ import annotations

import re


def pattern(address: str) -> re.Pattern[str]:
    """An ASP.NET route as a pattern: `{id}` is one part of the path, `{id:int}` digits, and
    `{*rest}` (or `{**rest}`) the rest of the path. The case does not count."""
    out = []
    for part in re.split(r"(\{[^}]+\})", address):
        if part.startswith("{") and part.endswith("}"):
            inner = part[1:-1]
            if inner.startswith("*"):
                out.append(r".+")
            elif inner.partition(":")[2].split("(")[0] == "int":
                out.append(r"\d+")
            else:
                out.append(r"[^/]+")
        else:
            out.append(re.escape(part))
    return re.compile("".join(out) + r"\Z", re.IGNORECASE)
