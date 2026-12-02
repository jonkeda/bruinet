"""Reads a Flask app's source and writes Bruinet's inventory of it (format 1).

It reads the code and never runs it, so it needs no Flask and no virtual environment: only the
standard library. What only the running app knows (a route added at run time, a dynamic import)
it cannot see; verify_routes.py compares its routes with the running app's.

    python flask_reader.py --root <source folder> --out inventory.json [--commit <sha>]

A unit is a route, a table, a template, a form, a function, a hook, a command or a static file.
A unit's module is its blueprint, or its file for code without one; the app factory's file is
the module "app".
"""

from __future__ import annotations

import argparse
import ast
import json
import re
import sys
from html.parser import HTMLParser
from pathlib import Path

VERSION = "flask-reader 0.1"
FORMAT = 1
SKIP_FOLDERS = {"tests", "test", ".venv", "venv", "instance", "node_modules", "__pycache__", "build", "dist", ".git"}
SQL_TABLE = re.compile(r"\b(?:FROM|INTO|UPDATE|JOIN|TABLE(?:\s+IF\s+(?:NOT\s+)?EXISTS)?)\s+[`\"\[]?(\w+)", re.IGNORECASE)
SQL_VERB = re.compile(r"^\s*(SELECT|INSERT|UPDATE|DELETE|CREATE|DROP|ALTER)\b", re.IGNORECASE)
JINJA_EXTENDS = re.compile(r"{%-?\s*extends\s+['\"]([^'\"]+)['\"]")
JINJA_INCLUDE = re.compile(r"{%-?\s*(?:include|import|from)\s+['\"]([^'\"]+)['\"]")
JINJA_BLOCK = re.compile(r"{%-?\s*block\s+(\w+)")
JINJA_URL_FOR = re.compile(r"url_for\(\s*['\"]([\w.]+)['\"]")
JINJA_TAG = re.compile(r"{[{%#].*?[}%#]}", re.DOTALL)


def dotted(node: ast.AST) -> str:
    """The name a decorator or a call is written with: bp.route, click.command, login_required."""
    if isinstance(node, ast.Call):
        return dotted(node.func)
    if isinstance(node, ast.Attribute):
        return f"{dotted(node.value)}.{node.attr}"
    if isinstance(node, ast.Name):
        return node.id
    return ""


def constant(node: ast.AST | None):
    """A literal's value, or the text of an f-string with its holes as {?}; None for anything computed."""
    if isinstance(node, ast.Constant):
        return node.value
    if isinstance(node, ast.JoinedStr):
        return "".join(part.value if isinstance(part, ast.Constant) else "{?}" for part in node.values)
    if isinstance(node, (ast.Tuple, ast.List)):
        return [constant(item) for item in node.elts]
    return None


def keyword(call: ast.Call, name: str):
    return next((constant(item.value) for item in call.keywords if item.arg == name), None)


class FormParser(HTMLParser):
    """The forms of a template: method, action, and the fields a browser would send."""

    def __init__(self) -> None:
        super().__init__()
        self.forms: list[dict] = []
        self.current: dict | None = None

    def handle_starttag(self, tag: str, attrs: list) -> None:
        values = dict(attrs)
        if tag == "form":
            self.current = {"method": (values.get("method") or "get").upper(), "action": values.get("action") or "",
                            "fields": [], "line": self.getpos()[0], "submits": [],
                            "script": [name for name in ("onsubmit",) if name in values]}
            self.forms.append(self.current)
        elif self.current is not None and tag in ("input", "textarea", "select", "button"):
            kind = (values.get("type") or ("submit" if tag == "button" else "text")).lower() if tag in ("input", "button") else tag
            if kind in ("submit", "image", "button", "reset"):
                self.current["submits"].append(values.get("value") or "")
                if "onclick" in values:
                    self.current["script"].append("onclick")
            elif values.get("name"):
                field = {"name": values["name"], "type": kind}
                for rule in ("required", "maxlength", "minlength", "pattern", "min", "max"):
                    if rule in values:
                        field[rule] = True if values[rule] is None else values[rule]
                self.current["fields"].append(field)

    def handle_endtag(self, tag: str) -> None:
        if tag == "form":
            self.current = None


class Reader:
    def __init__(self, root: Path) -> None:
        self.root = root
        self.units: dict[str, dict] = {}
        self.endpoints: dict[str, str] = {}      # endpoint name -> route unit id
        self.functions: dict[tuple[str, str], str] = {}   # (python module, name) -> unit id
        self.pending: list[tuple[dict, ast.AST, str, dict]] = []

    # ---- the units

    def add(self, unit_id: str, kind: str, module: str, name: str, path: Path, line: int, facts: dict | None = None) -> dict:
        unit = {"id": unit_id, "kind": kind, "module": module, "name": name,
                "file": path.relative_to(self.root).as_posix(), "line": line, "uses": [], "facts": facts or {}}
        if unit_id in self.units:
            raise SystemExit(f"Two units get the id {unit_id}: {self.units[unit_id]['file']} and {unit['file']}.")
        self.units[unit_id] = unit
        return unit

    def files(self, pattern: str):
        return sorted(path for path in self.root.rglob(pattern)
                      if not SKIP_FOLDERS.intersection(path.relative_to(self.root).parts[:-1]))

    # ---- python

    def read_python(self) -> None:
        trees = [(path, ast.parse(path.read_text(encoding="utf-8"), filename=str(path))) for path in self.files("*.py")]
        for path, tree in trees:
            blueprints = self.blueprints(tree)
            module = next(iter(blueprints.values()))["name"] if blueprints else ("app" if path.stem == "__init__" else path.stem)
            imports = self.imports(path, tree)
            for node, nested in self.functions_of(tree):
                self.function(path, module, node, blueprints, nested, imports)
            for call in (item for item in ast.walk(tree) if isinstance(item, ast.Call) and dotted(item).endswith(".add_url_rule")):
                rule, endpoint = constant(call.args[0]) if call.args else None, keyword(call, "endpoint")
                if rule and endpoint:
                    self.pending.append(({"alias": {"path": rule, "endpoint": endpoint}}, call, module, {}))

    def imports(self, path: Path, tree: ast.Module) -> dict[str, tuple[str, str | None]]:
        """What a file's names mean: a name -> (python module, function), or (python module, None) for a module."""
        package = path.relative_to(self.root).parent.as_posix().replace("/", ".")
        found: dict[str, tuple[str, str | None]] = {}
        for node in ast.walk(tree):
            if isinstance(node, ast.ImportFrom):
                base = ".".join(part for part in [".".join(package.split(".")[:len(package.split(".")) - node.level + 1]) if node.level else "", node.module or ""] if part)
                for alias in node.names:
                    # "from pkg import db" names a module; "from pkg.db import get_db" names a function. Both are kept.
                    found[alias.asname or alias.name] = (base, alias.name)
            elif isinstance(node, ast.Import):
                for alias in node.names:
                    found[alias.asname or alias.name.split(".")[0]] = (alias.name, None)
        return found

    def resolve(self, call: ast.Call, python_module: str, imports: dict) -> str | None:
        """The unit a call reaches, when it is a function of this app: by its own name, an imported name, or module.name."""
        target = call.func
        if isinstance(target, ast.Name):
            if (python_module, target.id) in self.functions:
                return self.functions[(python_module, target.id)]
            if target.id in imports:
                base, name = imports[target.id]
                return self.functions.get((base, name)) if name else None
        elif isinstance(target, ast.Attribute) and isinstance(target.value, ast.Name) and target.value.id in imports:
            base, name = imports[target.value.id]
            return self.functions.get((f"{base}.{name}" if name else base, target.attr))
        return None

    @staticmethod
    def blueprints(tree: ast.Module) -> dict[str, dict]:
        found = {}
        for node in tree.body:
            if isinstance(node, ast.Assign) and isinstance(node.value, ast.Call) and dotted(node.value).split(".")[-1] == "Blueprint":
                name = constant(node.value.args[0]) if node.value.args else None
                for target in node.targets:
                    if isinstance(target, ast.Name) and isinstance(name, str):
                        found[target.id] = {"name": name, "prefix": keyword(node.value, "url_prefix") or ""}
        return found

    @staticmethod
    def functions_of(tree: ast.Module):
        """Top-level functions, and the functions an app factory defines inside itself (its routes)."""
        for node in tree.body:
            if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)):
                yield node, False
                for inner in node.body:
                    if isinstance(inner, (ast.FunctionDef, ast.AsyncFunctionDef)):
                        yield inner, True

    def function(self, path: Path, module: str, node: ast.FunctionDef, blueprints: dict, nested: bool, imports: dict) -> None:
        decorators = [dotted(item) for item in node.decorator_list]
        route = next((item for item in node.decorator_list if isinstance(item, ast.Call) and dotted(item).endswith(".route")), None)
        python_module = path.relative_to(self.root).with_suffix("").as_posix().replace("/", ".")
        if route is not None:
            owner = dotted(route).rsplit(".", 1)[0]
            blueprint = blueprints.get(owner)
            methods = keyword(route, "methods") or ["GET"]
            rule = constant(route.args[0]) if route.args else ""
            endpoint = f"{blueprint['name']}.{node.name}" if blueprint else node.name
            facts = {"path": ((blueprint["prefix"] if blueprint else "") + rule) or "/", "methods": sorted(methods), "endpoint": endpoint,
                     "guards": [name for name in decorators if not name.endswith(".route")]}
            unit = self.add(f"{module}.route.{node.name}", "route", module, node.name, path, node.lineno, facts)
            self.endpoints[endpoint] = unit["id"]
        elif nested:
            return
        else:
            hook = next((name.rsplit(".", 1)[-1] for name in decorators if name.rsplit(".", 1)[-1] in
                         ("before_request", "before_app_request", "after_request", "after_app_request", "teardown_appcontext", "errorhandler")), None)
            command = next((item for item in node.decorator_list if isinstance(item, ast.Call) and dotted(item) in ("click.command", "command")), None)
            if command is not None:
                name = constant(command.args[0]) if command.args else node.name
                unit = self.add(f"{module}.command.{node.name}", "command", module, node.name, path, node.lineno, {"name": name})
            elif hook is not None:
                unit = self.add(f"{module}.hook.{node.name}", "hook", module, node.name, path, node.lineno, {"when": hook})
            else:
                unit = self.add(f"{module}.function.{node.name}", "function", module, node.name, path, node.lineno,
                                {"decorates": True} if any(isinstance(item, ast.FunctionDef) for item in node.body) and self.returns_inner(node) else {})
        self.functions[(python_module, node.name)] = unit["id"]
        self.pending.append((unit, node, module, {"python_module": python_module, "imports": imports}))

    @staticmethod
    def returns_inner(node: ast.FunctionDef) -> bool:
        inner = {item.name for item in node.body if isinstance(item, ast.FunctionDef)}
        return any(isinstance(item, ast.Return) and isinstance(item.value, ast.Name) and item.value.id in inner for item in node.body)

    def read_bodies(self) -> None:
        """What each function does: the templates it renders, the tables its SQL names, where it sends the browser."""
        for unit, node, module, where in self.pending:
            if "alias" in unit:
                # app.add_url_rule("/", endpoint="index"): a second address for a route that exists.
                wanted = unit["alias"]["endpoint"]
                target = self.endpoints.get(wanted) or next(
                    (unit_id for endpoint, unit_id in self.endpoints.items() if endpoint.split(".")[-1] == wanted), None)
                if target:
                    self.units[target]["facts"].setdefault("also_at", []).append(unit["alias"])
                continue

            facts, uses = unit["facts"], set()
            for call in (item for item in ast.walk(node) if isinstance(item, ast.Call)):
                name = dotted(call).rsplit(".", 1)[-1]
                first = constant(call.args[0]) if call.args else None
                if name == "render_template" and isinstance(first, str):
                    facts.setdefault("renders", []).append(first)
                elif name in ("execute", "executescript", "executemany") and isinstance(first, str):
                    verb = SQL_VERB.match(first)
                    tables = sorted({table.lower() for table in SQL_TABLE.findall(first)})
                    facts.setdefault("sql", []).append({"verb": verb.group(1).upper() if verb else "?", "tables": tables})
                    uses.update(f"table.{table}" for table in tables)
                elif name == "flash":
                    facts.setdefault("messages", [])
                elif name == "url_for" and isinstance(first, str):
                    facts.setdefault("links", []).append(first)
                elif name == "abort" and isinstance(first, int):
                    facts.setdefault("aborts", []).append(first)
                elif (reached := self.resolve(call, where["python_module"], where["imports"])) and reached != unit["id"]:
                    uses.add(reached)
            if "messages" in facts:
                facts["messages"] = self.messages(node)
            for decorator in getattr(node, "decorator_list", []):
                reached = self.resolve(ast.Call(func=decorator, args=[], keywords=[]) if not isinstance(decorator, ast.Call) else decorator,
                                       where["python_module"], where["imports"])
                if reached:
                    uses.add(reached)
            unit["_uses"] = uses

    @staticmethod
    def messages(node: ast.AST) -> list[str]:
        """Texts the function can show: literals passed to flash, and literals given to a name that is."""
        flashed = {call.args[0].id for call in ast.walk(node)
                   if isinstance(call, ast.Call) and dotted(call).rsplit(".", 1)[-1] == "flash" and call.args and isinstance(call.args[0], ast.Name)}
        found = [constant(call.args[0]) for call in ast.walk(node)
                 if isinstance(call, ast.Call) and dotted(call).rsplit(".", 1)[-1] == "flash" and call.args]
        for assign in (item for item in ast.walk(node) if isinstance(item, ast.Assign)):
            if any(isinstance(target, ast.Name) and target.id in flashed for target in assign.targets):
                found.append(constant(assign.value))
        return sorted({text for text in found if isinstance(text, str)})

    # ---- sql, templates, static files

    def read_sql(self) -> None:
        for path in self.files("*.sql"):
            text = path.read_text(encoding="utf-8")
            for match in re.finditer(r"CREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?[`\"\[]?(\w+)[`\"\]]?\s*\((.*?)\)\s*;", text, re.IGNORECASE | re.DOTALL):
                columns, keys = [], []
                for part in (item.strip() for item in self.split_columns(match.group(2))):
                    reference = re.match(r"FOREIGN\s+KEY\s*\((\w+)\)\s+REFERENCES\s+(\w+)", part, re.IGNORECASE)
                    if reference:
                        keys.append({"column": reference.group(1), "table": reference.group(2).lower()})
                    elif part and not re.match(r"(PRIMARY|UNIQUE|CHECK|CONSTRAINT)\b", part, re.IGNORECASE):
                        name, _, rest = part.partition(" ")
                        columns.append({"name": name.strip('`"[]'), "type": rest.split(" ")[0].upper() if rest else "",
                                        "rules": " ".join(rest.split(" ")[1:]).upper()})
                table = match.group(1).lower()
                unit = self.add(f"table.{table}", "table", "db", table, path, text.count("\n", 0, match.start()) + 1,
                                {"columns": columns, "references": keys})
                unit["_uses"] = {f"table.{key['table']}" for key in keys if key["table"] != table}

    @staticmethod
    def split_columns(body: str) -> list[str]:
        parts, depth, current = [], 0, ""
        for character in body:
            depth += (character == "(") - (character == ")")
            if character == "," and depth == 0:
                parts.append(current)
                current = ""
            else:
                current += character
        return parts + [current]

    def read_templates(self) -> None:
        for folder in sorted(path for path in self.root.rglob("templates") if path.is_dir() and not SKIP_FOLDERS.intersection(path.relative_to(self.root).parts)):
            for path in sorted(item for item in folder.rglob("*") if item.is_file()):
                name = path.relative_to(folder).as_posix()
                parts = Path(name).with_suffix("").parts
                module = parts[0] if len(parts) > 1 else "app"
                text = path.read_text(encoding="utf-8")
                unit = self.add(f"{module}.template.{'.'.join(parts[1:] or parts)}", "template", module, name, path, 1, {
                    "name": name, "extends": (JINJA_EXTENDS.findall(text) or [None])[0], "includes": JINJA_INCLUDE.findall(text),
                    "blocks": JINJA_BLOCK.findall(text), "links": sorted(set(JINJA_URL_FOR.findall(text)))})
                unit["_template"] = name
                parser = FormParser()
                parser.feed(JINJA_TAG.sub(lambda tag: " " * len(tag.group(0)) if "\n" not in tag.group(0) else tag.group(0), text))
                for number, form in enumerate(parser.forms, start=1):
                    suffix = "" if len(parser.forms) == 1 else f".{number}"
                    line = form.pop("line")
                    form["action"] = (JINJA_URL_FOR.findall(text.splitlines()[line - 1]) or [form["action"]])[0] if "{{" in text.splitlines()[line - 1] else form["action"]
                    child = self.add(f"{module}.form.{'.'.join(parts[1:] or parts)}{suffix}", "form", module, f"{name} form {number}", path, line, form)
                    child["_uses"] = {unit["id"]}

    def read_static(self) -> None:
        for folder in sorted(path for path in self.root.rglob("static") if path.is_dir() and not SKIP_FOLDERS.intersection(path.relative_to(self.root).parts)):
            for path in sorted(item for item in folder.rglob("*") if item.is_file()):
                name = path.relative_to(folder).as_posix()
                self.add(f"app.static.{name.replace('/', '.')}", "static", "app", name, path, 1, {"name": name})

    # ---- putting it together

    def link(self) -> None:
        templates = {unit["_template"]: unit["id"] for unit in self.units.values() if "_template" in unit}
        for unit in self.units.values():
            uses = unit.pop("_uses", set())
            facts = unit["facts"]
            uses.update(templates[name] for name in facts.get("renders", []) if name in templates)
            if unit["kind"] == "template":
                uses.update(templates[name] for name in [facts.get("extends"), *facts.get("includes", [])] if name in templates)
            uses.update(self.endpoints[name] for name in facts.get("links", []) if name in self.endpoints)
            if unit["kind"] == "form" and facts.get("action") in self.endpoints:
                uses.add(self.endpoints[facts["action"]])
            unit.pop("_template", None)
            unit["uses"] = sorted(used for used in uses if used in self.units and used != unit["id"])

    def read(self) -> list[dict]:
        self.read_python()
        self.read_sql()
        self.read_templates()
        self.read_static()
        self.read_bodies()
        self.link()
        return sorted(self.units.values(), key=lambda unit: unit["id"])


def inventory(root: Path, commit: str | None, shown: str | None = None) -> dict:
    """The inventory of the app in root. shown is the root as the record keeps it: as it was given, not this machine's path."""
    return {"format": FORMAT, "reader": VERSION,
            "source": {"root": shown or root.as_posix(), "commit": commit, "language": "python", "framework": "flask"},
            "units": Reader(root).read()}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--root", required=True, type=Path, help="the folder of the app's source")
    parser.add_argument("--out", type=Path, help="the inventory file to write; standard output when not given")
    parser.add_argument("--commit", help="the commit the source is at, for the record")
    args = parser.parse_args(argv)
    if not args.root.is_dir():
        parser.error(f"{args.root} is not a folder")
    text = json.dumps(inventory(args.root.resolve(), args.commit, args.root.as_posix()), indent=2, ensure_ascii=False) + "\n"
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(text, encoding="utf-8", newline="\n")
        units = json.loads(text)["units"]
        kinds = sorted({unit["kind"] for unit in units})
        print(f"{len(units)} units in {args.out}: " + ", ".join(f"{sum(unit['kind'] == kind for unit in units)} {kind}" for kind in kinds), file=sys.stderr)
    else:
        sys.stdout.write(text)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
