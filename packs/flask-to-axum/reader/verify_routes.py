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
    """The routes the reader read. An address or methods it could not read (the fact "unread") is left out."""
    with open(path, encoding="utf-8") as file:
        units = json.load(file)["units"]
    found = set()
    for unit in (unit for unit in units if unit["kind"] == "route"):
        facts = unit["facts"]
        for place in [facts, *facts.get("also_at", [])]:
            # A second address has the route's methods, unless it names its own.
            if not place.get("unread") and "path" in place:
                found.update((place["path"], method) for method in place.get("methods", facts["methods"]))
    return found


def unread_routes(path: str) -> list[str]:
    """The routes with an address or methods the reader could not read: they are not compared."""
    with open(path, encoding="utf-8") as file:
        units = json.load(file)["units"]
    return sorted(unit["id"] for unit in units if unit["kind"] == "route"
                  and any(place.get("unread") for place in [unit["facts"], *unit["facts"].get("also_at", [])]))


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("inventory")
    parser.add_argument("--app", required=True, help="module:factory or module:app, as Flask's --app takes it")
    args = parser.parse_args()
    read, running = inventory_routes(args.inventory), app_routes(args.app)
    for unit in unread_routes(args.inventory):
        print(f"{unit} has an address or methods the reader could not read: it is not compared.")
    for path, method in sorted(running - read):
        print(f"The app serves {method} {path}, and the inventory does not have it.")
    for path, method in sorted(read - running):
        print(f"The inventory has {method} {path}, and the app does not serve it.")
    print(f"{len(running & read)} routes in both, {len(running - read)} only in the app, {len(read - running)} only in the inventory", file=sys.stderr)
    return 0 if read == running else 1


if __name__ == "__main__":
    raise SystemExit(main())
