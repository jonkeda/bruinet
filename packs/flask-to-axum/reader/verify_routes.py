"""Compares an inventory's routes with the routes the app itself has when it runs.

The reader reads code and never runs it, so it can miss a route added at run time. This script
imports the app and asks Flask. Run it with the app's own Python (its virtual environment) and
its source folder as the working folder:

    python verify_routes.py inventory.json --app flaskr:create_app

Exit 0 when both have the same routes, 1 with a line per difference.
"""

from __future__ import annotations

import argparse
import importlib
import json
import os
import sys


def app_routes(spec: str) -> set[tuple[str, str]]:
    sys.path.insert(0, os.getcwd())
    module_name, _, factory = spec.partition(":")
    target = getattr(importlib.import_module(module_name), factory or "app")
    app = target() if callable(target) and not hasattr(target, "url_map") else target
    return {(rule.rule, method) for rule in app.url_map.iter_rules() if rule.endpoint != "static"
            for method in rule.methods - {"HEAD", "OPTIONS"}}


def inventory_routes(path: str) -> set[tuple[str, str]]:
    with open(path, encoding="utf-8") as file:
        units = json.load(file)["units"]
    found = set()
    for unit in (unit for unit in units if unit["kind"] == "route"):
        facts = unit["facts"]
        for address in [facts["path"], *[alias["path"] for alias in facts.get("also_at", [])]]:
            found.update((address, method) for method in facts["methods"])
    return found


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("inventory")
    parser.add_argument("--app", required=True, help="module:factory or module:app, as Flask's --app takes it")
    args = parser.parse_args()
    read, running = inventory_routes(args.inventory), app_routes(args.app)
    for path, method in sorted(running - read):
        print(f"The app serves {method} {path}, and the inventory does not have it.")
    for path, method in sorted(read - running):
        print(f"The inventory has {method} {path}, and the app does not serve it.")
    print(f"{len(running & read)} routes in both, {len(running - read)} only in the app, {len(read - running)} only in the inventory", file=sys.stderr)
    return 0 if read == running else 1


if __name__ == "__main__":
    raise SystemExit(main())
