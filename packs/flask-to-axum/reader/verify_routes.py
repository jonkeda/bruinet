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


def app_rules(spec: str) -> list[tuple[str, str, set[str]]]:
    """The running app's rules: the endpoint, the address and the methods of each."""
    sys.path.insert(0, os.getcwd())
    module_name, _, factory = spec.partition(":")
    target = getattr(importlib.import_module(module_name), factory or "app")
    app = target() if callable(target) and not hasattr(target, "url_map") else target
    return [(rule.endpoint, rule.rule, set(rule.methods)) for rule in app.url_map.iter_rules() if rule.endpoint != "static"]


def app_routes(rules: list[tuple[str, str, set[str]]]) -> set[tuple[str, str]]:
    return {(address, method) for endpoint, address, methods in rules for method in methods - {"HEAD", "OPTIONS"}}


def left_out(path: str, rules: list[tuple[str, str, set[str]]]) -> list[str]:
    """A line for each route that is not compared, with what the running app serves for its endpoint: the evidence to extend the reader with."""
    with open(path, encoding="utf-8") as file:
        units = {unit["id"]: unit for unit in json.load(file)["units"]}
    said = []
    for unit_id in unread_routes(path):
        endpoint = units[unit_id]["facts"].get("endpoint")
        served = [f"{','.join(sorted(methods - {'HEAD', 'OPTIONS'}))} {address}" for name, address, methods in rules if name == endpoint]
        said.append(f"{unit_id} is not compared: the reader could not read its address or its methods. "
                    + (f"The app serves {'; '.join(served) or 'nothing'} for the endpoint {endpoint}." if endpoint else "The inventory has no endpoint for it."))
    return said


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
    rules = app_rules(args.app)
    read, running = inventory_routes(args.inventory), app_routes(rules)
    for line in left_out(args.inventory, rules):
        print(line)
    for path, method in sorted(running - read):
        print(f"The app serves {method} {path}, and the inventory does not have it.")
    for path, method in sorted(read - running):
        print(f"The inventory has {method} {path}, and the app does not serve it.")
    print(f"{len(running & read)} routes in both, {len(running - read)} only in the app, {len(read - running)} only in the inventory", file=sys.stderr)
    return 0 if read == running else 1


if __name__ == "__main__":
    raise SystemExit(main())
