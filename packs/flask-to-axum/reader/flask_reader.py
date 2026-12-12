"""Reads a Flask app's source and writes Bruinet's inventory of it (format 1).

It reads the code and never runs it, so it needs no Flask and no virtual environment: only the
standard library. What only the running app knows (a route added at run time, a dynamic import)
it cannot see; verify_routes.py compares its routes with the running app's.

    python flask_reader.py --root <source folder> --out inventory.json [--commit <sha>]

A unit is a route, a table, a template, a form, a function, a hook, a command, a static file,
a plain class or a file's setup (its top-level statements).
A unit's module is its blueprint, or its file for code without one; the app factory's file is
the module "app". A file in a blueprint's package belongs to that blueprint. A table is in "db".

Tables come from CREATE TABLE in .sql files and from model classes; forms from templates and from
form classes. A method of a class is a function, named Class.method, unless the language or a library
calls it. Migrations and translations are no units: the inventory's own facts name them.

What could not be read is never guessed. A fact that holds an expression as it was written is named
in the unit's "unread", and the inventory's "warnings" say where: they are printed too.
"""

from __future__ import annotations

import argparse
import ast
import builtins
import json
import re
import sys
from html.parser import HTMLParser
from pathlib import Path

VERSION = "flask-reader 0.9"
FORMAT = 2
# What is skipped, and where. A package of the app may have any of these names anywhere else.
TOOL_FOLDERS = {".venv", "venv", "node_modules", "__pycache__", ".git", ".tox", ".mypy_cache", ".pytest_cache"}   # anywhere
TEST_FOLDERS = {"tests", "test"}                 # at the root, or beside the app's package
BUILD_FOLDERS = {"build", "dist", "instance"}    # at the root, when it is no package
TEST_FILES = re.compile(r"(tests?|conftest|test_\w+)\.py$")   # at the root, or beside the app's package
ROUTE_WORDS = {"route": None, "get": "GET", "post": "POST", "put": "PUT", "delete": "DELETE", "patch": "PATCH"}
HTTP_METHODS = ("get", "post", "put", "delete", "patch", "head", "options")
VIEW_BASES = {"MethodView", "View"}
# Where Flask serves the app's own `static` folder when nothing says otherwise. `static_url_path` is not read. A
# blueprint's static folder is served under its prefix or its own `static_url_path`: its files get no address.
STATIC_AT = "/static"
STATIC_FILE = re.compile(r"url_for\(\s*['\"]static['\"]\s*,\s*filename\s*=\s*['\"]([^'\"]+)['\"]")
ADDRESS_TEXT = re.compile(r"['\"](/[\w\-./]+)['\"]|(?:href|action|src)\s*=\s*['\"](/)['\"]")   # '/translate', and "/" only as a link
SQL_TABLE = re.compile(r"\b(?:FROM|INTO|UPDATE|JOIN|TABLE(?:\s+IF\s+(?:NOT\s+)?EXISTS)?)\s+[`\"\[]?(\w+)", re.IGNORECASE)
SQL_REFERENCES = r"REFERENCES\s+[`\"\[]?(\w+)[`\"\]]?(?:\s*\(\s*(\w+)\s*\))?"   # the table, and the column when it is named
SQL_VERB = re.compile(r"^\s*(SELECT|INSERT|UPDATE|DELETE|CREATE|DROP|ALTER)\b", re.IGNORECASE)
JINJA_EXTENDS = re.compile(r"{%-?\s*extends\s+['\"]([^'\"]+)['\"]")
JINJA_INCLUDE = re.compile(r"{%-?\s*(?:include|import|from)\s+['\"]([^'\"]+)['\"]")
JINJA_BLOCK = re.compile(r"{%-?\s*block\s+(\w+)")
JINJA_URL_FOR = re.compile(r"url_for\(\s*['\"]([\w.]+)['\"]")
JINJA_TAG = re.compile(r"{[{%#].*?[}%#]}", re.DOTALL)
JINJA_MACRO = re.compile(r"{%-?\s*macro\s+(\w+)\s*\((.*?)\)\s*-?%}.*?{%-?\s*endmacro\s*-?%}", re.DOTALL)
JINJA_IMPORT_AS = re.compile(r"{%-?\s*import\s+['\"]([^'\"]+)['\"]\s+as\s+(\w+)")
JINJA_FROM = re.compile(r"{%-?\s*from\s+['\"]([^'\"]+)['\"]\s+import\s+(.*?)-?%}", re.DOTALL)
JINJA_MACRO_CALL = re.compile(r"(?<![\w.])(?:(\w+)\.)?(\w+)\(")
# What a decorator hands to the framework: Flask's own, then Flask-Login's, Flask-Babel's and Flask-HTTPAuth's.
HOOKS = ("before_request", "before_app_request", "after_request", "after_app_request", "teardown_request", "teardown_app_request",
         "teardown_appcontext", "errorhandler", "app_errorhandler", "shell_context_processor",
         "before_first_request", "before_app_first_request", "context_processor", "app_context_processor",
         "url_value_preprocessor", "app_url_value_preprocessor", "url_defaults", "app_url_defaults",
         "template_filter", "app_template_filter", "template_test", "app_template_test", "template_global", "app_template_global",
         "user_loader", "request_loader", "unauthorized_handler", "needs_refresh_handler",
         "localeselector", "timezoneselector", "verify_password", "verify_token", "get_user_roles")
# What a library's name stands for. An edge never goes through a library's name unless it is declared here.
# A guard sends a visitor to the endpoint in the first setting, with the message in the second.
GUARDS = {("flask_login", "login_required"): ("login_view", "login_message"),
          ("flask_login", "fresh_login_required"): ("refresh_view", "needs_refresh_message")}
# A name that stands for the object a hook gives.
PROXIES = {("flask_login", "current_user"): "user_loader"}
PLAIN_VALUES = (ast.Constant, ast.List, ast.Dict, ast.Set, ast.Tuple, ast.ListComp, ast.DictComp, ast.SetComp, ast.GeneratorExp, ast.JoinedStr)
NAMED_HOOKS = ("template_filter", "app_template_filter", "template_test", "app_template_test", "template_global", "app_template_global")
JINJA_CALL = re.compile(r"(?<![\w.])([A-Za-z_]\w*)\.(\w+)\(")        # form.submit( : a call on a variable
JINJA_METHOD = re.compile(r"(?<![\w.])([A-Za-z_]\w*)((?:\.\w+)*)\.(\w+)\(")   # post.author.avatar( : the variable, the way, the method
JINJA_FOR = re.compile(r"{%-?\s*for\s+[\w\s,]+?\s+in\s+(\w+)\s*-?%}")   # for field in form : the form is drawn whole
FORM_BASES = {"FlaskForm", "Form"}
COLUMN_CALLS = ("Column", "mapped_column")
GETTEXT = ("_", "_l", "gettext", "lazy_gettext")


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


def last(name: str) -> str:
    """The last part of a dotted name: sa.String is String."""
    return name.rsplit(".", 1)[-1]


def text(node: ast.AST | None):
    """A literal's text, also when it is given to a translation call: _("Name") is Name."""
    if isinstance(node, ast.Call) and last(dotted(node)) in GETTEXT and node.args:
        return constant(node.args[0])
    return constant(node)


def sql_value(written):
    """A default as SQL writes it: a number as a number, a quoted text without its quotes, anything else as written."""
    if not isinstance(written, str):
        return written
    if written.startswith("'") and written.endswith("'") and len(written) > 1:
        return written[1:-1]
    return int(written) if re.fullmatch(r"-?\d+", written) else float(written) if re.fullmatch(r"-?\d+\.\d+", written) else written


def statements(body: list):
    """The statements of a body, and those under an if, a try, a with or a loop in it: what is defined there is defined."""
    for node in body:
        yield node
        for part in ("body", "orelse", "finalbody") if not isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)) else ():
            yield from statements(getattr(node, part, []))
        for handler in getattr(node, "handlers", []):
            yield from statements(handler.body)


def snake(name: str) -> str:
    """The table name Flask-SQLAlchemy gives a model class without __tablename__: MemberNote is member_note."""
    return re.sub(r"((?<=[a-z0-9])[A-Z]|(?!^)[A-Z](?=[a-z]))", r"_\1", name).lower().lstrip("_")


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
                            "fields": [], "line": self.getpos()[0], "from": self.getpos(), "to": None, "submits": [],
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
            if self.current is not None:
                self.current["to"] = self.getpos()
            self.current = None


class Reader:
    def __init__(self, root: Path) -> None:
        self.root = root
        self.units: dict[str, dict] = {}
        self.facts: dict = {}                    # what holds for the whole app, and is no unit
        self.left_out: list[Path] = []           # folders that are not the app's behaviour
        self.endpoints: dict[str, str] = {}      # endpoint name -> route unit id
        self.functions: dict[tuple[str, str], str] = {}   # (python module, name) -> unit id
        self.classes: dict[tuple[str, str], str] = {}     # (python module, name) -> the unit id of a model, a table or a form
        self.blueprint_of: dict[tuple[str, str], dict] = {}   # (python module, variable) -> the blueprint
        self.tables: dict[tuple[str, str], str] = {}      # (python module, name) -> table name
        self.methods: dict[str, list[str]] = {}           # a method's name -> the method units of that name
        self.inside: set[str] = set()                     # the python modules and packages of the app
        self.given: dict[tuple[str, str], set[str]] = {}  # (template, variable) -> the form classes routes give it
        self.pending: list[tuple[dict, ast.AST, str, dict]] = []
        self.warnings: list[str] = []                     # what was skipped or could not be read
        self.blueprint_static: list[tuple] = []           # (file, line, blueprint, static_folder as written) of each blueprint that has one
        self.defined: set[tuple[str, str]] = set()        # (python module, name) of every function and class
        self.rules: dict[tuple[str, str], list] = {}      # (python module, name) -> the add_url_rule calls that name it
        self.values: dict[tuple[str, str], str] = {}      # (python module, name) -> the setup unit that sets the name
        self.made: dict[tuple[str, str], object] = {}     # (python module, name) -> how a top-level name was made
        self.class_keys: set[tuple[str, str]] = set()     # (python module, name) of every class that has a unit
        self.relations: dict[tuple[str, str], dict] = {}  # (python module, class) -> a relation's name -> the tables behind it
        self.settings: dict[str, list[str]] = {}          # a setting's name -> the class units that give it a value
        self.guard_units: dict[str, str] = {}             # a guard's setting (login_view) -> the unit that sets it
        self.proxies: dict[tuple[str, str], tuple] = {}   # a declared name -> (the hook's unit, the class it gives or None)
        self.bases: dict[tuple[str, str], list] = {}      # (python module, class) -> the classes of the app it is made from
        self.route_addresses: dict[str, set[str]] | None = None

    # ---- the units

    def add(self, unit_id: str, kind: str, module: str, name: str, path: Path, line: int, facts: dict | None = None) -> dict:
        unit = {"id": unit_id, "kind": kind, "namespace": module, "name": name,
                "file": path.relative_to(self.root).as_posix(), "line": line, "uses": [], "addresses": [], "at": [], "facts": facts or {}}
        if unit_id in self.units:
            raise SystemExit(f"Two units get the id {unit_id}: {self.units[unit_id]['file']} and {unit['file']}.")
        self.units[unit_id] = unit
        return unit

    def warn(self, path: Path, line: int | None, message: str) -> None:
        place = path.relative_to(self.root).as_posix() + (f":{line}" if line else "")
        if f"{place}: {message}" not in self.warnings:
            self.warnings.append(f"{place}: {message}")

    def skip_reason(self, path: Path) -> str | None:
        """Why a file is not read, or None. A tests folder and a build folder are skipped only where they usually are."""
        parts = path.relative_to(self.root).parts
        if TOOL_FOLDERS.intersection(parts[:-1]):
            return "a tool's folder"
        if any(folder in path.parents for folder in self.left_out):
            return "migrations"
        if TEST_FOLDERS.intersection(parts[:-1][:2]):
            return "a tests folder"
        if len(parts) > 1 and parts[0] in BUILD_FOLDERS and not (self.root / parts[0] / "__init__.py").is_file():
            return "a build or instance folder"
        if len(parts) <= 2 and TEST_FILES.match(parts[-1]):
            return "a test file"
        return None

    def skipped(self, path: Path) -> bool:
        return self.skip_reason(path) is not None

    def files(self, pattern: str):
        return sorted(path for path in self.root.rglob(pattern) if not self.skipped(path))

    def folders(self, name: str):
        return sorted(path for path in self.root.rglob(name) if path.is_dir() and not self.skipped(path / "x"))

    def text_of(self, path: Path) -> str | None:
        """A file's text. A file that is not UTF-8 is read with its bad bytes replaced; one that is no text gives None."""
        data = path.read_bytes()
        try:
            return data.decode("utf-8-sig")
        except UnicodeDecodeError:
            if b"\x00" in data:
                self.warn(path, None, "it is no text; it was not read")
                return None
            self.warn(path, None, "it is not UTF-8; the bytes that could not be read were replaced")
            return data.decode("utf-8", errors="replace")

    def parse(self, path: Path) -> ast.Module | None:
        """A Python file's tree, or None with a warning. Python reads a mark at the start and a coding line by itself."""
        data = path.read_bytes()
        try:
            tree = ast.parse(data, filename=str(path))
            try:
                data.decode("utf-8")
            except UnicodeDecodeError:
                if not any(re.search(rb"coding[:=]", line) for line in data.splitlines()[:2]):
                    self.warn(path, None, "it is not UTF-8 and names no coding; Python read it, a text in it may be wrong")
            return tree
        except (SyntaxError, ValueError) as error:
            try:
                data.decode("utf-8")
            except UnicodeDecodeError:
                try:
                    tree = ast.parse(data.decode("utf-8", errors="replace"), filename=str(path))
                    self.warn(path, None, "it is not UTF-8; the bytes that could not be read were replaced")
                    return tree
                except (SyntaxError, ValueError) as again:
                    error = again
            self.warn(path, getattr(error, "lineno", None), f"it could not be read as Python ({getattr(error, 'msg', error)}); nothing of it is in the inventory")
            return None

    # ---- what is no unit

    def read_left_out(self) -> None:
        """Migrations and translations: the inventory says they are there, and they are no units."""
        folders = [env.parent for env in sorted(self.root.rglob("env.py"))
                   if (env.parent / "versions").is_dir() and not self.skipped(env)]
        if folders:
            self.left_out.extend(folders)
            self.facts["migrations"] = {"folders": [folder.relative_to(self.root).as_posix() for folder in folders],
                                        "versions": sum(1 for folder in folders for item in (folder / "versions").glob("*.py"))}
        catalogs = [path for path in self.files("*.po") if path.parent.name == "LC_MESSAGES"]
        if catalogs:
            self.facts["translations"] = {
                "folders": sorted({path.parents[2].relative_to(self.root).as_posix() for path in catalogs}),
                "languages": sorted({path.parents[1].name for path in catalogs})}

    # ---- python

    def read_python(self) -> None:
        files, tools = [], set()
        for path in sorted(self.root.rglob("*.py")):
            reason = self.skip_reason(path)
            if reason == "a tool's folder":
                parts = path.relative_to(self.root).parts
                tools.add("/".join(parts[:next(index for index, part in enumerate(parts) if part in TOOL_FOLDERS) + 1]))
            elif reason and reason != "migrations":   # the inventory's facts name the migrations
                self.warn(path, None, f"skipped ({reason})")
            elif reason is None and (tree := self.parse(path)) is not None:
                files.append((path, tree, self.python_module(path), self.imports(path, tree)))
        self.warnings.extend(f"{folder}: skipped (a tool's folder)" for folder in sorted(tools))
        for path, tree, python_module, imports in files:
            for variable, blueprint in self.blueprints(tree).items():
                self.blueprint_of[(python_module, variable)] = blueprint
                line, folder = blueprint.pop("line"), blueprint.pop("static")
                if folder is not None:
                    self.blueprint_static.append((path, line, blueprint["name"], folder))
            for node, nested in self.functions_of(tree):
                self.defined.add((python_module, node.name))
            self.defined.update((python_module, node.name) for node in statements(tree.body) if isinstance(node, ast.ClassDef))
        for path, tree, python_module, imports in files:
            # app.register_blueprint(bp, url_prefix="/auth"): the prefix given here replaces the blueprint's own, as Flask does.
            for call in (item for item in ast.walk(tree) if isinstance(item, ast.Call) and dotted(item).endswith(".register_blueprint")):
                blueprint = self.blueprint_of.get(self.key(call.args[0], python_module, imports, self.blueprint_of)) if call.args else None
                prefix = next((word.value for word in call.keywords if word.arg == "url_prefix"), None)
                if blueprint is not None and prefix is not None:
                    blueprint["prefix"], blueprint["unread"] = (constant(prefix), None) if isinstance(constant(prefix), str) else ("", ast.unparse(prefix))
        modules = self.modules_of(files)
        self.inside = {python_module.rsplit(".", count)[0] for python_module in modules for count in range(python_module.count(".") + 1)}
        for path, tree, python_module, imports in files:
            self.read_rules(path, tree, python_module, imports, modules[python_module])
        self.read_classes(files, modules)
        for path, tree, python_module, imports in files:
            where = {"python_module": python_module, "imports": imports, "groups": {}}
            for node, nested in self.functions_of(tree):
                self.function(path, modules[python_module], node, nested, where)
                if not nested:
                    for inner in (inner for inner in statements(node.body) if isinstance(inner, ast.ClassDef)):
                        self.warn(path, inner.lineno, f"the class {inner.name} is made inside the function {node.name}; it and its methods are no units")
            self.setup(path, tree, python_module, imports, modules[python_module])

    def setup(self, path: Path, tree: ast.Module, python_module: str, imports: dict, module: str) -> None:
        """A file's top-level statements that are no import and no definition, and not read as a unit or a module: one unit."""
        def skipped(node: ast.AST) -> bool:
            names = [target.id for target in getattr(node, "targets", []) if isinstance(target, ast.Name)]
            return (not isinstance(node, (ast.Assign, ast.AnnAssign, ast.AugAssign, ast.Expr, ast.Delete, ast.Assert, ast.Raise))
                    or (isinstance(node, ast.Expr) and isinstance(node.value, ast.Constant))   # a text that stands alone
                    or any((python_module, name) in self.blueprint_of or (python_module, name) in self.tables for name in names))

        found = [node for node in statements(tree.body) if not skipped(node)]
        kinds: dict[str, set] = {}
        for node in (node for node in statements(tree.body) if isinstance(node, ast.Assign)):
            for target in (target for target in node.targets if isinstance(target, ast.Name)):
                kinds.setdefault(target.id, set()).add(self.made_by(node.value, python_module, imports))
        self.made.update({(python_module, name): next(iter(how)) if len(how) == 1 else "other" for name, how in kinds.items()})
        if not found:
            return
        name = path.parent.name if path.stem == "__init__" and path.parent != self.root else path.stem
        unit = self.add(f"{module}.setup.{name}", "setup", module, name, path, found[0].lineno, {"sets": [ast.unparse(node) for node in found]})
        for node in found:
            for target in (target for item in getattr(node, "targets", [getattr(node, "target", None)]) if item is not None for target in ast.walk(item)):
                if isinstance(target, ast.Name) and isinstance(target.ctx, ast.Store):
                    self.values[(python_module, target.id)] = unit["id"]
        self.pending.append((unit, ast.Module(body=found, type_ignores=[]), module, {"python_module": python_module, "imports": imports, "top": True}))

    def outside(self, name: str, python_module: str, imports: dict) -> bool:
        """Whether a name is not the app's: imported from outside it, or the language's own."""
        if name in imports:
            return imports[name][0] not in self.inside
        return (python_module, name) not in self.defined and (python_module, name) not in self.made and hasattr(builtins, name)

    def made_by(self, value: ast.AST, python_module: str, imports: dict):
        """How a value was made: "plain" (a literal, a display, a comprehension), "outside" (a call of a name from outside
        the app), the class's key for Class(...) of the app, or "other"."""
        if isinstance(value, PLAIN_VALUES):
            return "plain"
        if isinstance(value, ast.Call):
            found = self.key(value.func, python_module, imports, self.class_keys)
            if found in self.class_keys:
                return found
            root = value.func
            while isinstance(root, (ast.Attribute, ast.Subscript, ast.Call)):
                root = root.func if isinstance(root, ast.Call) else root.value
            if isinstance(root, ast.Name) and self.outside(root.id, python_module, imports):
                return "outside"
        return "other"

    def locals_of(self, node: ast.AST, where: dict) -> dict:
        """How each name a function sets was made, by made_by; "other" for a parameter and for a name made in two ways."""
        direct = {id(target): self.made_by(assign.value, where["python_module"], where["imports"])
                  for assign in ast.walk(node) if isinstance(assign, ast.Assign) for target in assign.targets if isinstance(target, ast.Name)}
        found: dict[str, set] = {}
        for item in ast.walk(node):
            if isinstance(item, ast.arg):
                found.setdefault(item.arg, set()).add("other")
            elif isinstance(item, ast.Name) and isinstance(item.ctx, ast.Store):
                found.setdefault(item.id, set()).add(direct.get(id(item), "other"))
        return {name: next(iter(how)) if len(how) == 1 else "other" for name, how in found.items()}

    def read_rules(self, path: Path, tree: ast.Module, python_module: str, imports: dict, module: str) -> None:
        """app.add_url_rule(...): a route for the function or the view class it names, or a second address for an endpoint."""
        for call in (item for item in ast.walk(tree) if isinstance(item, ast.Call) and dotted(item).endswith(".add_url_rule")):
            view = call.args[2] if len(call.args) > 2 else next((word.value for word in call.keywords if word.arg == "view_func"), None)
            endpoint = constant(call.args[1]) if len(call.args) > 1 else keyword(call, "endpoint")
            blueprint = self.blueprint_of.get(self.key(call.func.value, python_module, imports, self.blueprint_of))
            made = isinstance(view, ast.Call) and isinstance(view.func, ast.Attribute) and view.func.attr == "as_view"   # Items.as_view("items")
            if made and not isinstance(endpoint, str):
                endpoint = constant(view.args[0]) if view.args else keyword(view, "name")
            named = self.key(view.func.value if made else view, python_module, imports, self.defined) if view is not None else None
            if named in self.defined:
                self.rules.setdefault(named, []).append((call, blueprint, endpoint if isinstance(endpoint, str) else None, path))
            elif view is None and isinstance(endpoint, str):
                rule, read = self.address(call, blueprint)
                if read:
                    self.pending.append(({"alias": {"path": rule, "endpoint": endpoint}}, call, module, {}))
                else:
                    self.warn(path, call.lineno, f"the address of a rule for the endpoint {endpoint} is no literal: {rule}; it is not in the inventory")
            else:
                self.warn(path, call.lineno, f"a rule whose view is not a function or a class of the app: {ast.unparse(call)[:80]}; it is not in the inventory")

    @staticmethod
    def address(call: ast.Call, blueprint: dict | None) -> tuple[str, bool]:
        """A rule's address with its blueprint's prefix, and whether it was read. An address that is no literal is given as written."""
        node = call.args[0] if call.args else next((word.value for word in call.keywords if word.arg == "rule"), None)
        prefix, unread = (blueprint["prefix"], blueprint.get("unread")) if blueprint else ("", None)
        if (node is None or (isinstance(node, ast.Constant) and isinstance(node.value, str))) and not unread:
            return (prefix + (node.value if node is not None else "")) or "/", True
        written = ast.unparse(node) if node is not None else "''"
        return (f"{unread} + {written}" if unread else f"{prefix!r} + {written}" if prefix else written), False

    def routes_of(self, path: Path, name: str, calls: list, answers: list[str] | None = None) -> tuple[dict, list[str]]:
        """A route's facts from every place that gives it an address: (the call, its blueprint, the method the word says, the endpoint).

        answers are the methods a place has when it names none: GET for a function, a view class's own.
        """
        facts: dict = {}
        endpoints = []
        for call, blueprint, word, endpoint in calls:
            rule, read = self.address(call, blueprint)
            given = next((item.value for item in call.keywords if item.arg == "methods"), None)
            methods = [word] if word else (answers or ["GET"]) if given is None else constant(given)
            written = None
            if not isinstance(methods, list) or not all(isinstance(method, str) for method in methods):
                methods, written = [], ast.unparse(given)
            unread = ([] if read else ["path"]) + (["methods"] if written else [])
            if not read:
                self.warn(path, call.lineno, f"the address of the route {name} is no literal: {rule}")
            if written:
                self.warn(path, call.lineno, f"the methods of the route {name} are no literal: {written}")
            endpoint = endpoint or keyword(call, "endpoint") or name
            endpoint = f"{blueprint['name']}.{endpoint}" if blueprint else endpoint
            endpoints.append(endpoint)
            one = {"path": rule, "methods": sorted(methods), **({"methods_written": written} if written else {}), "endpoint": endpoint}
            if not facts:
                facts = {**one, "unread": unread}
            else:   # a second @route or rule for one function: a second address for the same route
                if one["methods"] == facts["methods"] and not written:
                    del one["methods"]
                facts.setdefault("also_at", []).append({**one, **({"unread": unread} if unread else {})})
        return facts, endpoints

    def modules_of(self, files: list) -> dict[str, str]:
        """Each file's module. Two files of one name that no blueprint tells apart are named with their package."""
        modules, plain = {}, {}
        for path, tree, python_module, imports in files:
            module = self.module_of(path, python_module)
            if module is None:
                depth = len(path.relative_to(self.root).parts)
                module = path.stem if path.stem != "__init__" else "app" if depth <= 2 else path.parent.name   # the first package is the app
                plain.setdefault(module, []).append(python_module)
            modules[python_module] = module
        for module, same in plain.items():
            if len(same) > 1:
                for python_module in same:
                    parts = python_module.split(".")
                    wider = "_".join(parts[-2:])
                    modules[python_module] = wider if sum(other.split(".")[-2:] == parts[-2:] for other in same) == 1 else "_".join(parts)
        return modules

    def python_module(self, path: Path) -> str:
        """The name Python imports a file by. A package's __init__.py has the package's name."""
        parts = path.relative_to(self.root).with_suffix("").parts
        return ".".join(parts[:-1] if parts[-1] == "__init__" and len(parts) > 1 else parts)

    def module_of(self, path: Path, python_module: str) -> str | None:
        """A file's module by its blueprint: its own first one, or that of the nearest package around it. None without one."""
        packages = [python_module] + [python_module.rsplit(".", count)[0] for count in range(1, python_module.count(".") + 1)]
        for package in packages:
            own = [blueprint for (owner, _), blueprint in self.blueprint_of.items() if owner == package]
            if own and (package == python_module or (self.root / package.replace(".", "/") / "__init__.py").is_file()):
                return own[0]["name"]
        return None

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

    @staticmethod
    def key(node: ast.AST, python_module: str, imports: dict, known: dict) -> tuple[str, str] | None:
        """Where a name is defined, as (python module, name): the file's own name, an imported name, or module.name."""
        if isinstance(node, ast.Name):
            if (python_module, node.id) in known:
                return python_module, node.id
            if node.id in imports:
                base, name = imports[node.id]
                return (base, name) if name else None
        elif isinstance(node, ast.Attribute) and isinstance(node.value, ast.Name) and node.value.id in imports:
            base, name = imports[node.value.id]
            return (f"{base}.{name}" if name else base), node.attr
        elif isinstance(node, ast.Attribute) and isinstance(node.value, ast.Name) and (f"{python_module}.{node.value.id}", node.attr) in known:
            return f"{python_module}.{node.value.id}", node.attr   # Class.method, in the class's own file
        return None

    def resolve(self, call: ast.Call, python_module: str, imports: dict) -> str | None:
        """The unit a call reaches, when it is a function of this app: by its own name, an imported name, or module.name."""
        return self.functions.get(self.key(call.func, python_module, imports, self.functions))

    @staticmethod
    def blueprints(tree: ast.Module) -> dict[str, dict]:
        found = {}
        for node in statements(tree.body):
            if isinstance(node, ast.Assign) and isinstance(node.value, ast.Call) and dotted(node.value).split(".")[-1] == "Blueprint":
                name = constant(node.value.args[0]) if node.value.args else None
                prefix = next((word.value for word in node.value.keywords if word.arg == "url_prefix"), None)
                for target in node.targets:
                    if isinstance(target, ast.Name) and isinstance(name, str):
                        static = next((word.value for word in node.value.keywords if word.arg == "static_folder"), None)
                        found[target.id] = {"name": name, "prefix": keyword(node.value, "url_prefix") or "", "line": node.lineno,
                                            "static": None if static is None or constant(static) is None and isinstance(static, ast.Constant) else static,
                                            "unread": ast.unparse(prefix) if prefix is not None and not isinstance(prefix, ast.Constant) else None}
        return found

    # ---- classes: models and forms

    def read_classes(self, files: list, modules: dict[str, str]) -> None:
        """A model class and an association table are tables. A form class is a form."""
        classes, kinds = {}, {}
        for path, tree, python_module, imports in files:
            for node in (item for item in statements(tree.body) if isinstance(item, ast.ClassDef)):
                classes[(python_module, node.name)] = (path, node, imports)
                bases = {last(dotted(base)) for base in node.bases}
                if "Model" in bases or self.class_value(node, "__tablename__") is not None:
                    kinds[(python_module, node.name)] = "table"
                elif bases & FORM_BASES:
                    kinds[(python_module, node.name)] = "form"
                elif bases & VIEW_BASES:
                    kinds[(python_module, node.name)] = "view"
        changed = True
        while changed:   # a class made from a model or a form of this app is one too
            changed = False
            for (python_module, name), (path, node, imports) in classes.items():
                parent = next((kinds[found] for found in (self.key(base, python_module, imports, classes) for base in node.bases) if found in kinds), None)
                if parent and (python_module, name) not in kinds:
                    kinds[(python_module, name)], changed = parent, True

        abstract = {found for found in classes if self.class_value(classes[found][1], "__abstract__") is True}
        self.bases = {(python_module, name): [base for base in (self.key(base, python_module, imports, classes) for base in node.bases) if base in classes]
                      for (python_module, name), (path, node, imports) in classes.items()}
        models = [(found, *classes[found]) for found in classes if kinds.get(found) == "table" and found not in abstract]
        for (python_module, name), path, node, imports in models:
            self.tables[(python_module, name)] = self.class_value(node, "__tablename__") or snake(name)
        links = []
        for path, tree, python_module, imports in files:
            for node in (item for item in statements(tree.body) if isinstance(item, ast.Assign) and isinstance(item.value, ast.Call)):
                table = constant(node.value.args[0]) if node.value.args else None
                if last(dotted(node.value)) == "Table" and isinstance(table, str) and isinstance(node.targets[0], ast.Name):
                    self.tables[(python_module, node.targets[0].id)] = table
                    links.append((python_module, path, node, imports))
        for found, table in self.tables.items():
            self.classes[found] = f"table.{table}"
        self.class_keys.update(found for found, path, node, imports in models)

        for python_module, path, node, imports in links:
            columns = [self.column(None, call, None, python_module, imports) for call in node.value.args[1:] if isinstance(call, ast.Call) and last(dotted(call)) == "Column"]
            self.table(node.targets[0].id, path, node.lineno, python_module, {"variable": node.targets[0].id, "columns": columns})
        def inherited(found: tuple[str, str]) -> list[dict]:
            """The columns a class has from the classes it is made from, each with the class it is from. A table of its own gives none."""
            columns = []
            for base in self.bases[found]:
                if kinds.get(base) != "table" or base in abstract:
                    base_path, base_node, base_imports = classes[base]
                    own = self.class_body(base_node, base[0], base_imports)[0]
                    columns += inherited(base) + [{**column, "from": base[1]} for column in own]
            return columns

        for (python_module, name), path, node, imports in models:
            columns, relations = self.class_body(node, python_module, imports)
            methods = [{"name": item.name, "line": item.lineno} for item in node.body
                       if isinstance(item, (ast.FunctionDef, ast.AsyncFunctionDef)) and not self.method_is_unit("table", item.name)]
            columns = inherited((python_module, name)) + columns
            facts = {"class": name, "columns": columns}
            if relations:
                facts["relations"] = relations
                self.relations[(python_module, name)] = {relation["name"]: [relation[side] for side in ("to", "secondary") if side in relation]
                                                         for relation in relations}
            if methods:
                facts["methods"] = methods
            self.table(name, path, node.lineno, python_module, facts)
            # A model made from an abstract model or a mixin of the app needs it.
            self.units[f"table.{self.tables[(python_module, name)]}"]["_made_from"] = [
                base for base in self.bases[(python_module, name)] if kinds.get(base) != "table" or base in abstract]

        for found in (found for found in classes if kinds.get(found) == "form"):
            self.form_class(found, *classes[found], modules[found[0]], kinds, classes)
        for found in (found for found in classes if kinds.get(found) == "view"):
            self.view_class(found, *classes[found], modules[found[0]])
        for found in (found for found in classes if found not in kinds or (kinds[found] == "table" and found in abstract)):
            self.plain_class(found, *classes[found], modules[found[0]], found in abstract)
        self.class_keys.update(found for found in classes if found in self.classes)

        # A method is a function of its file's module, named with its class.
        for (python_module, name), (path, node, imports) in classes.items():
            module, owner = modules[python_module], self.classes.get((python_module, name))
            for item in (item for item in node.body if isinstance(item, (ast.FunctionDef, ast.AsyncFunctionDef))):
                if not self.method_is_unit(kinds.get((python_module, name)), item.name):
                    continue
                facts = {"of": owner, "class": name} if owner else {"class": name}
                marks = {last(dotted(decorator)) for decorator in item.decorator_list}
                facts.update({word: True for mark, word in (("staticmethod", "static"), ("classmethod", "classmethod"), ("property", "property")) if mark in marks})
                unit = self.add(f"{module}.function.{name}.{item.name}", "function", module, f"{name}.{item.name}", path, item.lineno, facts)
                unit["_uses"] = {owner} if owner else set()
                self.functions[(f"{python_module}.{name}", item.name)] = unit["id"]
                self.methods.setdefault(item.name, []).append(unit["id"])
                self.pending.append((unit, item, module, {"python_module": python_module, "imports": imports, "class": name}))

    @staticmethod
    def method_is_unit(kind: str | None, name: str) -> bool:
        """A method the app's code calls by its name. The language calls __repr__, a form library validate_<field>, a view class get and post."""
        return (not (name.startswith("__") and name.endswith("__")) and not (kind == "form" and name.startswith("validate_"))
                and not (kind == "view" and name in (*HTTP_METHODS, "dispatch_request")))

    def class_body(self, node: ast.ClassDef, python_module: str, imports: dict) -> tuple[list[dict], list[dict]]:
        """The columns and the relations a class's own body sets."""
        columns, relations = [], []
        for item in node.body:
            target = item.targets[0] if isinstance(item, ast.Assign) else getattr(item, "target", None)
            call = getattr(item, "value", None)
            if isinstance(target, ast.Name) and isinstance(call, ast.Call) and not isinstance(item, (ast.FunctionDef, ast.AsyncFunctionDef)):
                if last(dotted(call)) in COLUMN_CALLS:
                    columns.append(self.column(target.id, call, getattr(item, "annotation", None), python_module, imports))
                elif last(dotted(call)) == "relationship":
                    relations.append(self.relation(target.id, call, getattr(item, "annotation", None), python_module, imports))
        return columns, relations

    def method_of(self, found: tuple[str, str] | None, name: str) -> str | None:
        """The unit of a class's method, also when the class has it from a class of the app it is made from."""
        if found is None:
            return None
        return self.functions.get((".".join(found), name)) or next(
            (reached for reached in (self.method_of(base, name) for base in self.bases.get(found, [])) if reached), None)

    def plain_class(self, found: tuple[str, str], path: Path, node: ast.ClassDef, imports: dict, module: str, abstract: bool = False) -> None:
        """A class that is no table, no form and no view: a unit with the values its body sets.

        An abstract model and a mixin are such classes: what their body sets as columns is in columns, as a table's are.
        """
        python_module, name = found
        columns, relations = self.class_body(node, python_module, imports)
        held = {column["name"] for column in columns} | {relation["name"] for relation in relations}
        values, rest = [], []
        for item in node.body:
            target = item.targets[0] if isinstance(item, ast.Assign) else getattr(item, "target", None)
            if isinstance(item, (ast.FunctionDef, ast.AsyncFunctionDef)):
                continue
            rest.append(item)
            if isinstance(target, ast.Name) and (target.id in held or (target.id.startswith("__") and target.id.endswith("__"))):
                continue   # a column or a relation, or a word to the library (__abstract__)
            if isinstance(target, ast.Name) and getattr(item, "value", None) is not None:
                read = constant(item.value)
                plain = isinstance(item.value, ast.Constant) or (isinstance(read, list) and None not in read)
                value = {"name": target.id, "value": read if plain else "{?}"}
                # A value read from the environment: os.environ.get("X"), os.getenv("X"), os.environ["X"].
                env = next((constant(call.args[0]) for call in ast.walk(item.value) if isinstance(call, ast.Call) and call.args
                            and dotted(call).endswith(("environ.get", "getenv"))), None) or next(
                    (constant(read_at.slice) for read_at in ast.walk(item.value) if isinstance(read_at, ast.Subscript) and dotted(read_at.value).endswith("environ")), None)
                if isinstance(env, str):
                    value["env"] = env
                values.append(value)
        facts: dict = {"values": values}
        if abstract or columns or relations:
            facts = {**({"abstract": True} if abstract else {}), "columns": columns, **({"relations": relations} if relations else {}),
                     **({"values": values} if values else {})}
        others = [{"name": item.name, "line": item.lineno} for item in node.body
                  if isinstance(item, (ast.FunctionDef, ast.AsyncFunctionDef)) and not self.method_is_unit(None, item.name)]
        if others:
            facts["methods"] = others
        unit = self.add(f"{module}.class.{name}", "class", module, name, path, node.lineno, facts)
        self.classes[found] = unit["id"]
        for value in values:
            self.settings.setdefault(value["name"], []).append(unit["id"])
        body = [*(ast.Expr(value=base) for base in node.bases), *rest]
        self.pending.append((unit, ast.Module(body=body, type_ignores=[]), module, {"python_module": python_module, "imports": imports, "top": True}))

    def view_class(self, found: tuple[str, str], path: Path, node: ast.ClassDef, imports: dict, module: str) -> None:
        """A view class is a route: its address from the rule that names it, its methods from the methods it has."""
        python_module, name = found
        methods = [item for item in node.body if isinstance(item, (ast.FunctionDef, ast.AsyncFunctionDef))]
        answers = [item for item in methods if item.name in (*HTTP_METHODS, "dispatch_request")]
        verbs = sorted(item.name.upper() for item in answers if item.name in HTTP_METHODS) or self.class_value(node, "methods") or ["GET"]
        calls = [(call, blueprint, None, endpoint) for call, blueprint, endpoint, place in self.rules.get(found, [])]
        # A rule that names its methods is believed: methods=["GET"] on a class with get and post answers GET only.
        facts, endpoints = self.routes_of(path, name, calls, verbs)
        if facts:
            facts["view"] = "class"
        else:
            facts = {"methods": verbs, "view": "class", "unread": ["path"]}
            self.warn(path, node.lineno, f"no rule names the view class {name}; its address is not read")
        if not facts["unread"]:
            del facts["unread"]
        facts["handlers"] = [{"name": item.name, "line": item.lineno} for item in methods if not self.method_is_unit("view", item.name)]
        wrapped = next((item.value for item in node.body if isinstance(item, ast.Assign) and isinstance(item.value, (ast.List, ast.Tuple))
                        and any(isinstance(target, ast.Name) and target.id == "decorators" for target in item.targets)), None)
        unit = self.add(f"{module}.route.{name}", "route", module, name, path, node.lineno, facts)
        if wrapped is not None:
            # decorators = [login_required]: what wraps every method. Only a declared guard among them is followed.
            facts["guards"] = [dotted(item) or ast.unparse(item) for item in wrapped.elts]
            unit["_guards"] = {GUARDS[found][0] for found in (self.key(item, python_module, imports, {}) for item in wrapped.elts) if found in GUARDS}
            self.warn(path, node.lineno, f"the view class {name} has decorators ({', '.join(facts['guards'])}); only a declared guard among them is followed")
        self.classes[found] = unit["id"]
        self.endpoints.update({endpoint: unit["id"] for endpoint in endpoints})
        self.pending.append((unit, ast.Module(body=answers, type_ignores=[]), module, {"python_module": python_module, "imports": imports, "class": name}))

    @staticmethod
    def class_value(node: ast.ClassDef, name: str):
        """The literal a class body gives a name, or None."""
        return next((constant(item.value) for item in node.body if isinstance(item, ast.Assign)
                     and any(isinstance(target, ast.Name) and target.id == name for target in item.targets)), None)

    def table(self, name: str, path: Path, line: int, python_module: str, facts: dict) -> None:
        table = self.tables[(python_module, name)]
        facts["references"] = [{"column": column["name"], "table": column["refers"].rsplit(".", 1)[0]} for column in facts["columns"] if "refers" in column]
        unit = self.add(f"table.{table}", "table", "db", table, path, line, facts)
        # A table needs what its keys point to. A relation is the code's way to the other table: the code that reads it uses that.
        unit["_uses"] = {f"table.{key['table']}" for key in facts["references"] if key["table"] != table}

    def column(self, name: str | None, call: ast.Call, annotation: ast.AST | None, python_module: str, imports: dict) -> dict:
        """One column: its name, its type, whether it is the key, unique or indexed, and what it refers to."""
        fact: dict = {"name": name}
        for argument in call.args:
            if isinstance(argument, ast.Constant) and isinstance(argument.value, str) and "type" not in fact:
                fact["name"] = argument.value   # Column("name", Integer): the column's name in the table
            elif isinstance(argument, ast.Call) and last(dotted(argument)) == "ForeignKey" and argument.args:
                target = argument.args[0]
                owner = self.tables.get(self.key(target.value, python_module, imports, self.tables)) if isinstance(target, ast.Attribute) else None
                fact["refers"] = f"{owner}.{target.attr}" if owner else constant(target) if isinstance(constant(target), str) else ast.unparse(target)
            elif "type" not in fact:
                fact["type"] = self.type_name(argument)
        optional, inner = self.annotated(annotation)
        if "type" not in fact:
            fact["type"] = self.type_name(inner) if inner is not None else ""
        refers = fact.pop("refers", None)
        for rule, word in (("primary_key", "key"), ("unique", "unique"), ("index", "index")):
            if keyword(call, rule) is True:
                fact[word] = True
        # Written, or else: a key and a typed column without Optional are not null, any other column may be.
        typed = inner is not None
        fact["nullable"] = keyword(call, "nullable") if isinstance(keyword(call, "nullable"), bool) else False if "key" in fact else optional if typed else True
        # server_default is the database's default. default is given by the app's code when it writes a row.
        for word, name in (("server_default", "default"), ("default", "app_default")):
            given = next((item.value for item in call.keywords if item.arg == word), None)
            if isinstance(given, ast.Call) and last(dotted(given)) == "text" and given.args:
                given = given.args[0]   # text("CURRENT_TIMESTAMP")
            if given is not None and word == "server_default":
                fact[name] = "{?}" if constant(given) is None else sql_value(constant(given))
            elif given is not None:   # what the code gives: a constant as its value, anything computed as it was written
                fact[name] = given.value if isinstance(given, ast.Constant) else ast.unparse(given)
        if refers:
            fact["refers"] = refers
        return fact

    @staticmethod
    def type_name(node: ast.AST) -> str:
        """A type as it is written, without the name it was imported under: sa.String(64) is String(64)."""
        if isinstance(node, ast.Call):
            return f"{last(dotted(node))}({', '.join(ast.unparse(item) for item in [*node.args, *node.keywords])})"
        return last(dotted(node)) or ast.unparse(node)

    @staticmethod
    def annotated(annotation: ast.AST | None) -> tuple[bool, ast.AST | None]:
        """What Mapped[Optional[str]] says: whether the value may be missing, and the type inside."""
        inner = annotation.slice if isinstance(annotation, ast.Subscript) and last(dotted(annotation.value)).endswith("Mapped") else None
        if isinstance(inner, ast.Subscript) and last(dotted(inner.value)) == "Optional":
            return True, inner.slice
        if isinstance(inner, ast.BinOp) and isinstance(inner.op, ast.BitOr) and any(constant(side) is None and isinstance(side, ast.Constant) for side in (inner.left, inner.right)):
            return True, inner.right if isinstance(inner.left, ast.Constant) else inner.left
        return False, inner

    def relation(self, name: str, call: ast.Call, annotation: ast.AST | None, python_module: str, imports: dict) -> dict:
        """One relation of a model: the table on its other side, the association table between, and its other end."""
        target = call.args[0] if call.args else self.annotated(annotation)[1]
        fact = {"name": name, "to": self.table_of(target, python_module, imports)}
        secondary = next((item.value for item in call.keywords if item.arg == "secondary"), None)
        if secondary is not None:
            fact["secondary"] = self.table_of(secondary, python_module, imports)
        if isinstance(keyword(call, "back_populates"), str):
            fact["back_populates"] = keyword(call, "back_populates")
        return fact

    def table_of(self, node: ast.AST | None, python_module: str, imports: dict) -> str:
        """The table a relation names: by a class or a variable of this app, or by the class's name in quotes."""
        if isinstance(node, ast.Constant) and isinstance(node.value, str):
            named = [table for (owner, name), table in self.tables.items() if name == node.value.rsplit(".", 1)[-1]]
            same = self.tables.get((python_module, node.value))
            return same or (named[0] if len(named) == 1 else node.value)
        found = self.tables.get(self.key(node, python_module, imports, self.tables)) if node is not None else None
        return found or (ast.unparse(node) if node is not None else "")

    def form_class(self, found: tuple[str, str], path: Path, node: ast.ClassDef, imports: dict, module: str, kinds: dict, classes: dict) -> None:
        python_module, name = found
        fields, checks = [], []
        for item in node.body:
            call = getattr(item, "value", None)
            target = item.targets[0] if isinstance(item, ast.Assign) else getattr(item, "target", None)
            if isinstance(item, ast.FunctionDef) and item.name.startswith("validate_"):
                checks.append(item)
            elif isinstance(target, ast.Name) and isinstance(call, ast.Call) and last(dotted(call)).endswith("Field"):
                label = call.args[0] if call.args else next((word.value for word in call.keywords if word.arg == "label"), None)
                rules = next((word.value for word in call.keywords if word.arg == "validators"), call.args[1] if len(call.args) > 1 else None)
                field = {"name": target.id, "kind": last(dotted(call))}
                if isinstance(text(label), str):
                    field["label"] = text(label)
                field["validators"] = [self.validator(rule) for rule in getattr(rules, "elts", [])]
                fields.append(field)
        facts: dict = {"fields": fields}
        others = [{"name": item.name, "line": item.lineno} for item in node.body
                  if isinstance(item, (ast.FunctionDef, ast.AsyncFunctionDef)) and item not in checks and not self.method_is_unit("form", item.name)]
        if others:
            facts["methods"] = others
        if checks:
            facts["validate_methods"] = [item.name for item in checks]
            said = [text(error.exc.args[0]) for item in checks for error in ast.walk(item)
                    if isinstance(error, ast.Raise) and isinstance(error.exc, ast.Call) and error.exc.args]
            facts["messages"] = sorted({message for message in said if isinstance(message, str)})
        unit = self.add(f"{module}.form.{name}", "form", module, name, path, node.lineno, facts)
        self.classes[found] = unit["id"]
        # A form made from another form of this app has that form's fields too: the fact "inherits" names it.
        unit["_bases"] = [base for base in (self.key(base, python_module, imports, classes) for base in node.bases) if kinds.get(base) == "form"]
        self.pending.append((unit, node, module, {"python_module": python_module, "imports": imports}))

    @staticmethod
    def validator(rule: ast.AST) -> dict:
        """One validator of a field: its name and what it was given. Length(min=1, max=140), EqualTo('password')."""
        fact: dict = {"name": last(dotted(rule))}
        if isinstance(rule, ast.Call):
            fact.update({word.arg: text(word.value) if constant(word.value) is None else constant(word.value) for word in rule.keywords if word.arg})
            if rule.args:
                fact["args"] = [text(item) if constant(item) is None else constant(item) for item in rule.args]
        return fact

    # ---- functions

    @staticmethod
    def functions_of(tree: ast.Module):
        """Top-level functions, and the functions one of them defines inside itself (a factory's routes, hooks and commands).

        A function under an if, a try, a with or a loop counts as where that statement is.
        """
        for node in statements(tree.body):
            if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)):
                yield node, False
                for inner in statements(node.body):
                    if isinstance(inner, (ast.FunctionDef, ast.AsyncFunctionDef)):
                        yield inner, True

    def function(self, path: Path, module: str, node: ast.FunctionDef, nested: bool, where: dict) -> None:
        decorators = [dotted(item) for item in node.decorator_list]
        python_module, imports = where["python_module"], where["imports"]

        def blueprint_of(decorator: ast.AST) -> dict | None:
            owner = decorator.func if isinstance(decorator, ast.Call) else decorator
            return self.blueprint_of.get(self.key(owner.value, python_module, imports, self.blueprint_of)) if isinstance(owner, ast.Attribute) else None

        routes = [item for item in node.decorator_list if isinstance(item, ast.Call) and isinstance(item.func, ast.Attribute)
                  and item.func.attr in ROUTE_WORDS and (item.func.attr == "route" or item.args or keyword(item, "rule") is not None)]
        calls = [(item, blueprint_of(item), ROUTE_WORDS[item.func.attr], None) for item in routes]
        calls += [(call, blueprint, None, endpoint) for call, blueprint, endpoint, place in self.rules.get((python_module, node.name), [])]
        command = next((item for item in node.decorator_list if last(dotted(item)) in ("command", "group")), None)
        hook = next((item for item in node.decorator_list if last(dotted(item)) in HOOKS), None)
        if calls:
            facts, endpoints = self.routes_of(path, node.name, calls)
            unread = facts.pop("unread")
            also = facts.pop("also_at", None)
            facts["guards"] = [name for item, name in zip(node.decorator_list, decorators) if item not in routes]
            facts.update({"also_at": also} if also else {})
            facts.update({"unread": unread} if unread else {})
            module = calls[0][1]["name"] if calls[0][1] else module   # a route is in its blueprint's module
            unit = self.add(f"{module}.route.{node.name}", "route", module, node.name, path, node.lineno, facts)
            self.endpoints.update({endpoint: unit["id"] for endpoint in endpoints})
        elif command is not None:
            # The name a user types: the one given, or else the function's as the command library derives it.
            given = (constant(command.args[0]) if command.args else keyword(command, "name")) if isinstance(command, ast.Call) else None
            facts = {"name": given} if isinstance(given, str) else {"name": node.name.lower().replace("_", "-"), "derived": True}
            owner = dotted(command).rsplit(".", 1)[0]
            if owner in where["groups"]:
                facts["group"] = where["groups"][owner]
            if last(dotted(command)) == "group":
                facts["is_group"] = True
                where["groups"][node.name] = facts["name"]
            for word, fact in (("argument", "arguments"), ("option", "options")):
                found = [constant(item.args[0]) for item in node.decorator_list if isinstance(item, ast.Call) and last(dotted(item)) == word and item.args]
                if found:
                    facts[fact] = found
            unit = self.add(f"{module}.command.{node.name}", "command", module, node.name, path, node.lineno, facts)
        elif hook is not None:
            facts = {"when": last(dotted(hook))}
            given = hook.args[0] if isinstance(hook, ast.Call) and hook.args else None
            if facts["when"].endswith("errorhandler") and given is not None:
                # The status it answers, or the name of the exception.
                facts["handles"] = constant(given) if constant(given) is not None else dotted(given) or ast.unparse(given)
            elif facts["when"] in NAMED_HOOKS:
                facts["name"] = constant(given) if isinstance(constant(given), str) else node.name   # the name a template uses
            module = blueprint_of(hook)["name"] if blueprint_of(hook) else module   # a blueprint's hook is in its module
            unit = self.add(f"{module}.hook.{node.name}", "hook", module, node.name, path, node.lineno, facts)
        elif nested:
            return   # a plain function inside another is a part of it
        else:
            unit = self.add(f"{module}.function.{node.name}", "function", module, node.name, path, node.lineno,
                            {"decorates": True} if any(isinstance(item, ast.FunctionDef) for item in node.body) and self.returns_inner(node) else {})
        self.functions[(python_module, node.name)] = unit["id"]
        self.pending.append((unit, node, module, {"python_module": python_module, "imports": imports}))

    @staticmethod
    def returns_inner(node: ast.FunctionDef) -> bool:
        inner = {item.name for item in node.body if isinstance(item, ast.FunctionDef)}
        return any(isinstance(item, ast.Return) and isinstance(item.value, ast.Name) and item.value.id in inner for item in node.body)

    def read_proxies(self) -> None:
        """What each declared name stands for in this app: the hook that gives it, and the class when the hook names exactly one."""
        for proxy, when in PROXIES.items():
            for unit, node, module, where in self.pending:
                if unit.get("kind") == "hook" and unit["facts"].get("when") == when:
                    named = {self.key(name, where["python_module"], where["imports"], self.class_keys) for name in ast.walk(node)
                             if isinstance(name, (ast.Name, ast.Attribute))} & self.class_keys
                    self.proxies[proxy] = (unit["id"], next(iter(named)) if len(named) == 1 else None)

    def read_bodies(self) -> None:
        """What each function does: the templates it renders, the tables its SQL names, where it sends the browser."""
        self.read_proxies()
        for unit, node, module, where in self.pending:
            if "alias" in unit:
                # app.add_url_rule("/", endpoint="index"): a second address for a route that exists.
                wanted = unit["alias"]["endpoint"]
                target = self.endpoints.get(wanted) or next(
                    (unit_id for endpoint, unit_id in self.endpoints.items() if endpoint.split(".")[-1] == wanted), None)
                if target:
                    self.units[target]["facts"].setdefault("also_at", []).append(unit["alias"])
                continue

            facts, uses, flashes, names = unit["facts"], set(), False, []
            python_module, imports = where["python_module"], where["imports"]
            made = {} if where.get("top") else self.locals_of(node, where)
            through, as_value, settings = set(), set(), set()
            for call in (item for item in ast.walk(node) if isinstance(item, ast.Call)):
                name = dotted(call).rsplit(".", 1)[-1]
                first = constant(call.args[0]) if call.args else None
                if name == "render_template" and isinstance(first, str):
                    facts.setdefault("renders", []).append(first)
                    for word in (word for word in call.keywords if word.arg):
                        self.given.setdefault((first, word.arg), set()).update(self.forms_of(word.value, node, where))
                elif name in ("execute", "executescript", "executemany") and isinstance(first, str):
                    verb = SQL_VERB.match(first)
                    tables = sorted({table.lower() for table in SQL_TABLE.findall(first)})
                    facts.setdefault("sql", []).append({"verb": verb.group(1).upper() if verb else "?", "tables": tables})
                    uses.update(f"table.{table}" for table in tables)
                elif name == "flash":
                    flashes = True
                elif name == "url_for" and isinstance(first, str):
                    facts.setdefault("links", []).append(first)
                    if first == "static" and isinstance(keyword(call, "filename"), str):
                        unit.setdefault("_static", set()).add(keyword(call, "filename"))
                elif name == "abort" and isinstance(first if call.args else keyword(call, "code"), int):
                    facts.setdefault("aborts", []).append(first if call.args else keyword(call, "code"))
                elif name.endswith("_or_404"):   # first_or_404, get_or_404: the lookup answers 404 by itself
                    facts.setdefault("aborts", []).append(404)
                elif (reached := self.resolve(call, where["python_module"], where["imports"]) or self.own(call, where)) and reached != unit["id"]:
                    uses.add(reached)
                elif not reached and (called := self.called_by_name(call, where, made, uses)):
                    names.append(called)
            self.by_name(names, unit, uses)
            decorators = {id(part) for item in ast.walk(node) for decorator in getattr(item, "decorator_list", []) for part in ast.walk(decorator)}
            called_as = {id(call.func) for call in ast.walk(node) if isinstance(call, ast.Call)}
            for name in (item for item in ast.walk(node) if isinstance(item, (ast.Name, ast.Attribute)) and isinstance(item.ctx, ast.Load)):
                # A model, an association table, a form or a class that the code names.
                reached = self.classes.get(self.key(name, python_module, imports, self.classes))
                if reached and reached != unit["id"]:
                    uses.add(reached)
                if id(name) in decorators or (isinstance(name, ast.Name) and name.id in made):
                    continue   # a decorator is read by itself; a name the function sets is its own
                # A function of the app that is named: an edge. Where it is not the thing called, it is given as a value.
                reached = self.functions.get(self.key(name, python_module, imports, self.functions))
                if reached and reached != unit["id"]:
                    uses.add(reached)
                    if id(name) not in called_as:
                        as_value.add(dotted(name))
                # A name that a file's setup made.
                reached = self.values.get(self.key(name, python_module, imports, self.values))
                if reached and reached != unit["id"]:
                    uses.add(reached)
                # A declared name of a library that stands for what a hook of the app gives.
                proxy = self.proxies.get(self.key(name, python_module, imports, {}))
                if proxy:
                    through.add(dotted(name))
                    uses.update(item for item in (proxy[0], self.classes.get(proxy[1])) if item)
            for name in (item for item in ast.walk(node) if isinstance(item, ast.Attribute)):
                # A relation that is read: self.following, User.posts. The tables behind it are used.
                owner = (python_module, where["class"]) if isinstance(name.value, ast.Name) and name.value.id in ("self", "cls") and "class" in where \
                    else self.key(name.value, python_module, imports, self.relations)
                uses.update(f"table.{table}" for table in self.relations.get(owner, {}).get(name.attr, []))
            for item in ast.walk(node):
                # A setting that is read: current_app.config["KEY"], app.config.get("KEY").
                read = item.slice if isinstance(item, ast.Subscript) and last(dotted(item.value)) == "config" else \
                    item.args[0] if isinstance(item, ast.Call) and item.args and dotted(item).endswith("config.get") else None
                if isinstance(constant(read), str):
                    settings.add(constant(read))
                # What a declared guard needs: where it sends a visitor, and with which message.
                target = item.targets[0] if isinstance(item, ast.Assign) else None
                for view, message in GUARDS.values():
                    if isinstance(target, ast.Attribute) and target.attr == view and isinstance(constant(item.value), str):
                        facts.setdefault("links", []).append(constant(item.value))
                        self.guard_units[view] = unit["id"]
                    elif isinstance(target, ast.Attribute) and target.attr == message and isinstance(text(item.value), str):
                        unit.setdefault("_said", set()).add(text(item.value))
            for decorator in getattr(node, "decorator_list", []):
                guard = GUARDS.get(self.key(decorator.func if isinstance(decorator, ast.Call) else decorator, python_module, imports, {}))
                if guard:
                    unit.setdefault("_guards", set()).add(guard[0])
            for fact, found in (("through", through), ("as_value", as_value), ("settings", settings)):
                if found:
                    facts[fact] = sorted(found)
            for setting in settings:   # by name: the edge when exactly one class gives the setting a value
                if len(self.settings.get(setting, [])) == 1:
                    uses.update(self.settings[setting])
            if flashes or "_said" in unit:
                facts["messages"] = sorted({*(self.messages(node) if flashes else []), *unit.pop("_said", ())})
            if unit["kind"] != "form":   # a form's texts are its labels and its messages
                texts = sorted(self.texts(node) - set(facts.get("messages", [])))
                if texts:
                    facts["texts"] = texts
            for decorator in getattr(node, "decorator_list", []):
                reached = self.resolve(ast.Call(func=decorator, args=[], keywords=[]) if not isinstance(decorator, ast.Call) else decorator,
                                       where["python_module"], where["imports"])
                if reached:
                    uses.add(reached)
            unit.setdefault("_uses", set()).update(uses)

    def own(self, call: ast.Call, where: dict) -> str | None:
        """The method a method calls on its own object: self.name(...)."""
        target = call.func
        if "class" in where and isinstance(target, ast.Attribute) and isinstance(target.value, ast.Name) and target.value.id in ("self", "cls"):
            return self.method_of((where["python_module"], where["class"]), target.attr)
        return None

    def called_by_name(self, call: ast.Call, where: dict, made: dict, uses: set) -> str | None:
        """The name in x.name(...), when the call is to be taken by its name. What is known of x comes first:

        made from a class of the app, or a declared name: the edge is traced, and put in uses here;
        a literal, a name from outside the app, or a name made only as a plain value or by a call from outside: no edge;
        anything else: the name, for a guess that says it is one.
        """
        if not isinstance(call.func, ast.Attribute):
            return None
        python_module, imports = where["python_module"], where["imports"]
        receiver = root = call.func.value
        while isinstance(root, (ast.Attribute, ast.Subscript, ast.Call)):
            root = root.func if isinstance(root, ast.Call) else root.value
        proxy = self.proxies.get(self.key(receiver, python_module, imports, {}))
        known = proxy[1] if proxy else made.get(receiver.id) if isinstance(receiver, ast.Name) else None
        if isinstance(known, tuple):
            uses.update(item for item in [self.method_of(known, call.func.attr)] if item)
            return None
        if not isinstance(root, ast.Name):
            return None
        if isinstance(receiver, ast.Attribute):
            # self.following.add(...), User.following.add(...): a relation of the class is the library's collection.
            owner = (python_module, where["class"]) if receiver.value is root and root.id in ("self", "cls") and "class" in where \
                else self.key(receiver.value, python_module, imports, self.relations)
            if receiver.attr in self.relations.get(owner, {}):
                return None
        how = made[root.id] if root.id in made else self.made.get(self.key(root, python_module, imports, self.made))
        if how in ("plain", "outside") or (root.id not in made and self.outside(root.id, python_module, imports)):
            return None
        return call.func.attr

    def by_name(self, names: list[str], unit: dict, uses: set) -> None:
        """An edge to the one method of that name. It is a guess, so the unit's facts say which names were taken so."""
        for name in sorted(set(names)):
            found = [method for method in self.methods.get(name, []) if method != unit["id"]]
            if len(found) == 1:
                uses.add(found[0])
                unit["facts"].setdefault("by_name", []).append(name)
            elif found:
                unit["facts"].setdefault("by_name_unclear", []).append(name)

    def forms_of(self, value: ast.AST, node: ast.AST, where: dict) -> set[str]:
        """The form classes a route gives a template under one name: form=LoginForm(), or form=form after form = LoginForm()."""
        made = [value] if isinstance(value, ast.Call) else [] if not isinstance(value, ast.Name) else [
            assign.value for assign in ast.walk(node) if isinstance(assign, ast.Assign)
            and any(isinstance(target, ast.Name) and target.id == value.id for target in assign.targets)]
        found = {self.classes.get(self.key(call.func, where["python_module"], where["imports"], self.classes)) for call in made if isinstance(call, ast.Call)}
        return {unit_id for unit_id in found if unit_id and self.units[unit_id]["kind"] == "form"}

    @staticmethod
    def texts(node: ast.AST) -> set[str]:
        """Texts the code shows without flashing them: a literal in a translation call, or given to abort or jsonify."""
        found = []
        for call in (item for item in ast.walk(node) if isinstance(item, ast.Call)):
            name = last(dotted(call))
            if name in GETTEXT and call.args:
                found.append(constant(call.args[0]))
            elif name in ("abort", "jsonify"):
                given = [*call.args, *(word.value for word in call.keywords)]
                given += [value for item in given if isinstance(item, ast.Dict) for value in item.values]
                found.extend(constant(item) for item in given if not isinstance(item, ast.Dict))
        return {item for item in found if isinstance(item, str)}

    @staticmethod
    def messages(node: ast.AST) -> list[str]:
        """Texts the function can show: literals passed to flash, and literals given to a name that is."""
        flashed = {call.args[0].id for call in ast.walk(node)
                   if isinstance(call, ast.Call) and dotted(call).rsplit(".", 1)[-1] == "flash" and call.args and isinstance(call.args[0], ast.Name)}
        found = [text(call.args[0]) for call in ast.walk(node)
                 if isinstance(call, ast.Call) and dotted(call).rsplit(".", 1)[-1] == "flash" and call.args]
        for assign in (item for item in ast.walk(node) if isinstance(item, ast.Assign)):
            if any(isinstance(target, ast.Name) and target.id in flashed for target in assign.targets):
                found.append(text(assign.value))
        return sorted({text for text in found if isinstance(text, str)})

    # ---- sql, templates, static files

    def read_sql(self) -> None:
        for path in self.files("*.sql"):
            text = self.text_of(path) or ""
            for match in re.finditer(r"CREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?[`\"\[]?(\w+)[`\"\]]?\s*\((.*?)\)\s*;", text, re.IGNORECASE | re.DOTALL):
                columns, keys, refers = [], [], {}
                for part in (item.strip() for item in self.split_columns(match.group(2))):
                    reference = re.match(r"FOREIGN\s+KEY\s*\((\w+)\)\s+" + SQL_REFERENCES, part, re.IGNORECASE)
                    if reference:
                        keys.append({"column": reference.group(1), "table": reference.group(2).lower()})
                        refers[reference.group(1)] = ".".join(item for item in (reference.group(2).lower(), reference.group(3)) if item)
                    elif part and not re.match(r"(PRIMARY|UNIQUE|CHECK|CONSTRAINT)\b", part, re.IGNORECASE):
                        name, _, rest = part.partition(" ")
                        columns.append(self.sql_column(name.strip('`"[]'), rest))
                        if "refers" in columns[-1]:
                            keys.append({"column": columns[-1]["name"], "table": columns[-1]["refers"].split(".")[0]})
                for column in columns:
                    if column["name"] in refers:
                        column["refers"] = refers[column["name"]]
                table = match.group(1).lower()
                unit = self.add(f"table.{table}", "table", "db", table, path, text.count("\n", 0, match.start()) + 1,
                                {"columns": columns, "references": keys})
                unit["_uses"] = {f"table.{key['table']}" for key in keys if key["table"] != table}

    @staticmethod
    def sql_column(name: str, rest: str) -> dict:
        """One column, in the shape a model's column has. rules keeps the words as they were read."""
        column = {"name": name, "type": rest.split(" ")[0].upper() if rest else "", "rules": " ".join(rest.split(" ")[1:]).upper()}
        key = re.search(r"\bPRIMARY\s+KEY\b", rest, re.IGNORECASE) is not None
        column["nullable"] = not key and re.search(r"\bNOT\s+NULL\b", rest, re.IGNORECASE) is None
        if key:
            column["key"] = True
        if re.search(r"\bUNIQUE\b", rest, re.IGNORECASE):
            column["unique"] = True
        default = re.search(r"\bDEFAULT\s+(\(.*\)|'(?:[^']|'')*'|\S+)", rest, re.IGNORECASE)
        if default:
            column["default"] = sql_value(default.group(1))
        reference = re.search(r"\b" + SQL_REFERENCES, rest, re.IGNORECASE)
        if reference:
            column["refers"] = ".".join(item for item in (reference.group(1).lower(), reference.group(2)) if item)
        return column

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
        found = []
        addresses = self.addresses()
        for folder in self.folders("templates"):
            for path in sorted(item for item in folder.rglob("*") if item.is_file()):
                name = path.relative_to(folder).as_posix()
                # `.html` is left out of an id; any other ending stays in it, so that the text and the HTML
                # template of one mail are two units.
                ending = Path(name).suffix
                parts = Path(name).with_suffix("").parts
                if ending not in ("", ".html"):
                    parts = (*parts[:-1], f"{parts[-1]}_{ending[1:]}")
                module = parts[0] if len(parts) > 1 else "app"
                text = self.text_of(path)
                if text is None:
                    self.add(f"{module}.template.{'.'.join(parts[1:] or parts)}", "template", module, name, path, 1, {"name": name, "unread": ["text"]})
                    continue
                unit = self.add(f"{module}.template.{'.'.join(parts[1:] or parts)}", "template", module, name, path, 1, {
                    "name": name, "extends": (JINJA_EXTENDS.findall(text) or [None])[0], "includes": JINJA_INCLUDE.findall(text),
                    "blocks": JINJA_BLOCK.findall(text), "links": sorted(set(JINJA_URL_FOR.findall(text)))})
                unit["_template"] = name
                tags = JINJA_TAG.findall(text)
                uses, called = unit.setdefault("_uses", set()), []
                # A declared name needs no import in a template: current_user is there when the app has the hook.
                bare = {name: proxy for (library, name), proxy in self.proxies.items()}
                for stands in sorted(stands for stands in bare if any(re.search(rf"(?<![\w.]){stands}\b", tag) for tag in tags)):
                    unit["facts"].setdefault("through", []).append(stands)
                    uses.update(item for item in (bare[stands][0], self.classes.get(bare[stands][1])) if item)
                for variable, way, method in (found for tag in tags for found in JINJA_METHOD.findall(tag)):
                    if variable in bare:   # traced to the class the hook gives, when the call is on the name itself
                        if not way and bare[variable][1]:
                            uses.update(item for item in [self.functions.get((".".join(bare[variable][1]), method))] if item)
                    else:
                        called.append(method)
                self.by_name(called, unit, uses)
                unit["_static"] = set(STATIC_FILE.findall(text))
                self.by_address(text, unit)
                starts = [0, *(match.end() for match in re.finditer("\n", text))]
                parser = FormParser()
                parser.feed(JINJA_TAG.sub(lambda tag: " " * len(tag.group(0)) if "\n" not in tag.group(0) else tag.group(0), text))
                for form in parser.forms:
                    first, end = form.pop("from"), form.pop("to")
                    form["inside"] = text[starts[first[0] - 1] + first[1]:starts[end[0] - 1] + end[1] if end else len(text)]
                    form["loops"] = JINJA_FOR.findall(form["inside"])
                    form["calls"] = list(dict.fromkeys(call for tag in JINJA_TAG.findall(form.pop("inside")) for call in JINJA_CALL.findall(tag)))
                # A form in a macro is a way to draw any form, and no form of the app: the template names the macro.
                # A call of such a macro is a form of the template that calls it.
                macros = {}
                for match in JINJA_MACRO.finditer(text):
                    first, end = text.count("\n", 0, match.start()) + 1, text.count("\n", 0, match.end()) + 1
                    macros[match.group(1)] = {"span": (match.start(), match.end()), "parameters": self.parameters(match.group(2)),
                                              "form": next((form for form in parser.forms if first <= form["line"] <= end), None)}
                spans = [macro["span"] for macro in macros.values()]
                drawn = {id(macro["form"]) for macro in macros.values() if macro["form"]}
                if macros:
                    unit["facts"]["macros"] = list(macros)
                if drawn:
                    unit["facts"]["form_macros"] = sorted(macro for macro in macros if macros[macro]["form"])
                found.append({"name": name, "module": module, "parts": parts, "path": path, "text": text, "unit": unit, "macros": macros,
                              "written": [form for form in parser.forms if id(form) not in drawn],
                              "outside": lambda at, spans=spans: not any(first <= at < end for first, end in spans)})

        templates = {template["name"]: template for template in found}
        for template in found:
            name, module, text, unit = template["name"], template["module"], template["text"], template["unit"]
            forms = [(form.pop("line"), form, None) for form in template["written"]] + self.macro_forms(template, templates)
            forms.sort(key=lambda form: form[0])
            for number, (line, form, variables) in enumerate(forms, start=1):
                suffix = "" if len(forms) == 1 else f".{number}"
                if variables is None:   # a form written in the template
                    calls, loops = form.pop("calls"), form.pop("loops")
                    form["action"] = (JINJA_URL_FOR.findall(text.splitlines()[line - 1]) or [form["action"]])[0] if "{{" in text.splitlines()[line - 1] else form["action"]
                    variables = list(dict.fromkeys(variable for variable, called in calls))
                    if calls:
                        # A loop over the form draws all its fields: form.*
                        form["draws"] = [f"{variable}.{called}" for variable, called in calls] + [f"{variable}.*" for variable in loops if variable in variables]
                if "draws" in form:   # what the class gives is in the class: an empty list here would say the browser sends nothing
                    for word in ("fields", "submits"):
                        if word in form and not form[word]:
                            del form[word]
                child = self.add(f"{module}.form.{'.'.join(template['parts'][1:] or template['parts'])}{suffix}", "form", module,
                                 f"{name} form {number}", template["path"], line, form)
                child["_uses"] = {unit["id"], *form.pop("_uses", ())}
                child["_form_in"] = name
                if len(addresses.get(form.get("action"), ())) == 1:   # action="/login", written as text
                    child.setdefault("_addressed", set()).update(addresses[form["action"]])
                    form["by_address"] = [form["action"]]
                if variables:
                    # What the form draws of a form class. The class is found from the routes that render the template.
                    child["_draws_in"] = (name, variables)

    @staticmethod
    def parameters(written: str) -> list[tuple[str, object]]:
        """A macro's parameters with their defaults as written; None for one without a default that can be read."""
        try:
            arguments = ast.parse(f"def macro({written}): pass").body[0].args
        except SyntaxError:
            return []
        names = [argument.arg for argument in arguments.args]
        defaults = [None] * (len(names) - len(arguments.defaults)) + [constant(default) for default in arguments.defaults]
        return list(zip(names, defaults))

    def macro_forms(self, template: dict, templates: dict) -> list[tuple[int, dict, list[str]]]:
        """The forms a template draws by calling a macro: the line, the form's facts, and the variables given to the macro."""
        text = template["text"]
        aliases = {alias: source for source, alias in JINJA_IMPORT_AS.findall(text)}
        names = {name: (template["name"], name) for name in template["macros"]}
        for source, imported in JINJA_FROM.findall(text):
            for part in imported.replace("with context", "").replace("without context", "").split(","):
                words = part.split()
                if words:
                    names[words[-1]] = (source, words[0])
        found = []
        for tag in (tag for tag in JINJA_TAG.finditer(text) if tag.group(0).startswith("{{") and template["outside"](tag.start())):
            for match in JINJA_MACRO_CALL.finditer(tag.group(0)):
                source, name = (aliases.get(match.group(1)), match.group(2)) if match.group(1) else names.get(match.group(2), (None, None))
                if source is None:
                    continue
                call = self.call_at(tag.group(0), match.start())
                macro = templates[source]["macros"].get(name) if source in templates else None
                arguments = [argument for argument in (call.args if call else []) if isinstance(argument, ast.Name)]
                line = text.count("\n", 0, tag.start() + match.start()) + 1
                if source not in templates:
                    # A macro of a library: the reader has no file for it. It is a form when it is given a form class.
                    variables = [argument.id for argument in arguments if self.given.get((template["name"], argument.id))]
                    if variables:
                        found.append((line, {"macro": name}, variables))
                    continue
                if macro is None or macro["form"] is None:
                    continue
                parameters = [parameter for parameter, default in macro["parameters"]]
                given = dict(zip(parameters, call.args if call else [])) | {word.arg: word.value for word in (call.keywords if call else []) if word.arg}
                form = {"macro": name, "_uses": {templates[source]["unit"]["id"]}}
                for word in ("method", "action"):
                    # The call's argument, or the macro's default, or what the macro's <form> writes when that is a plain text.
                    written = macro["form"][word]
                    value = constant(given[word]) if word in given else dict(macro["parameters"]).get(word) if word in parameters \
                        else written if written == written.strip() else None
                    if word in given and not isinstance(value, str):
                        value = (JINJA_URL_FOR.findall(ast.unparse(given[word])) or [None if word == "method" else ast.unparse(given[word])])[0]
                    if isinstance(value, str):
                        form[word] = value.upper() if word == "method" else value
                passed = {parameter: value.id for parameter, value in given.items() if isinstance(value, ast.Name)}
                draws = [f"{passed[variable]}.{called}" for variable, called in macro["form"]["calls"] if variable in passed]
                draws += [f"{passed[variable]}.*" for variable in macro["form"]["loops"] if variable in passed]
                # What the macro's own HTML writes between <form> and </form>.
                form.update({word: list(macro["form"][word]) for word in ("fields", "submits", "script")})
                if draws:
                    form["draws"] = draws
                found.append((line, form, list(dict.fromkeys(passed.values()))))
        return found

    @staticmethod
    def call_at(tag: str, start: int) -> ast.Call | None:
        """The call that starts at a place in a tag, read as Python reads it; None when it is no Python."""
        depth, opened = 0, tag.index("(", start)
        for at in range(opened, len(tag)):
            depth += (tag[at] == "(") - (tag[at] == ")")
            if depth == 0:
                try:
                    parsed = ast.parse(tag[start:at + 1].strip(), mode="eval").body
                except SyntaxError:
                    return None
                return parsed if isinstance(parsed, ast.Call) else None
        return None

    def addresses(self) -> dict[str, set[str]]:
        """Each address a route was read to have, and the routes that have it."""
        if self.route_addresses is None:
            self.route_addresses = {}
            for route in (unit for unit in self.units.values() if unit["kind"] == "route"):
                for place in (route["facts"], *route["facts"].get("also_at", [])):
                    if "path" in place and "path" not in place.get("unread", []):
                        self.route_addresses.setdefault(place["path"], set()).add(route["id"])
        return self.route_addresses

    def by_address(self, text: str, unit: dict) -> None:
        """An address written as text (fetch('/translate'), href="/"): an edge when it is exactly one route's, and the facts say so."""
        addresses = self.addresses()
        for written in sorted({first or second for first, second in ADDRESS_TEXT.findall(text)} & set(addresses)):
            if len(addresses[written]) == 1:
                unit.setdefault("_addressed", set()).update(addresses[written])
            unit["facts"].setdefault("by_address" if len(addresses[written]) == 1 else "by_address_unclear", []).append(written)

    def read_static(self) -> None:
        # A blueprint's static folder is served under the blueprint's prefix or its own `static_url_path`. Which is not
        # read, so its files get no address: a guess would be a wrong row in a route table.
        of_blueprint = {}
        for file, line, blueprint, written in self.blueprint_static:
            folder = (file.parent / constant(written)).resolve() if isinstance(constant(written), str) else None
            if folder is not None and folder.name == "static" and folder.is_dir():
                of_blueprint[folder] = blueprint
            else:
                self.warn(file, line, f"the blueprint {blueprint!r} has the static folder {ast.unparse(written)}; its files were not read")
        for folder in self.folders("static"):
            for path in sorted(item for item in folder.rglob("*") if item.is_file()):
                name = path.relative_to(folder).as_posix()
                unit = self.add(f"app.static.{name.replace('/', '.')}", "static", "app", name, path, 1, {"name": name})
                unit["_static_name"] = name
                if folder.resolve() in of_blueprint:
                    unit["facts"]["unread"] = ["at"]
                    self.warn(path, None, f"a static file of the blueprint {of_blueprint[folder.resolve()]!r}; its address was not read")
                else:
                    # The app's static route as Flask writes it, and the file's own address.
                    unit["at"] = [f"{STATIC_AT}/<path:filename>", f"{STATIC_AT}/{name}"]
                # A script of the app is read for addresses as a template is. A packed file (.min.js) is a library's, and is not.
                if path.suffix in (".js", ".mjs") and not name.endswith((".min.js", ".min.mjs")) and (text := self.text_of(path)) is not None:
                    self.by_address(text, unit)

    # ---- putting it together

    def link(self) -> None:
        templates = {unit["_template"]: unit["id"] for unit in self.units.values() if "_template" in unit}
        statics = {unit.pop("_static_name"): unit["id"] for unit in self.units.values() if "_static_name" in unit}
        for unit in self.units.values():
            uses = unit.pop("_uses", set())
            # What the unit only names the address of: a link, a redirect, a form's target, an address written as text.
            addressed = unit.pop("_addressed", set())
            facts = unit["facts"]
            uses.update(statics[name] for name in unit.pop("_static", ()) if name in statics)
            if "_form_in" in unit:
                # A form that posts to its own page: to the routes that render its template and take POST.
                template = unit.pop("_form_in")
                own = sorted(route["id"] for route in self.units.values() if route["kind"] == "route" and template in route["facts"].get("renders", [])
                             and "POST" in route["facts"]["methods"]) if facts.get("method") == "POST" and facts.get("action") == "" else []
                if own:
                    facts["posts_to"] = own
                    addressed.update(own)
            uses.update(templates[name] for name in facts.get("renders", []) if name in templates)
            if unit["kind"] == "template":
                uses.update(templates[name] for name in [facts.get("extends"), *facts.get("includes", [])] if name in templates)
            addressed.update(self.endpoints[name] for name in facts.get("links", []) if name in self.endpoints)
            if unit["kind"] == "form" and facts.get("action") in self.endpoints:
                addressed.add(self.endpoints[facts["action"]])
            if unit.get("_bases"):
                facts["inherits"] = sorted(self.classes[base] for base in unit["_bases"])
                uses.update(facts["inherits"])
            unit.pop("_bases", None)
            uses.update(self.classes[base] for base in unit.pop("_made_from", ()) if base in self.classes)
            uses.update(self.guard_units[view] for view in unit.pop("_guards", ()) if view in self.guard_units)
            if "_draws_in" in unit:
                template, variables = unit.pop("_draws_in")
                drawn = set().union(*(self.given.get((template, variable), set()) for variable in variables))
                if len(drawn) == 1:   # one form class, from every route that renders the template
                    facts["of"] = next(iter(drawn))
                    uses.add(facts["of"])
            unit.pop("_template", None)
            if unit["kind"] == "route":
                # Where it answers: its own address and every second one that was read, each once, as written.
                places = [place["path"] for place in (facts, *facts.get("also_at", [])) if "path" in place and "path" not in place.get("unread", [])]
                unit["at"] = list(dict.fromkeys(places))
            # A unit that also runs the other's code uses it as code: `addresses` holds what is named and nothing more.
            unit["addresses"] = sorted(used for used in addressed - uses if used in self.units and used != unit["id"])
            unit["uses"] = sorted(used for used in uses | addressed if used in self.units and used != unit["id"])

    def read(self) -> list[dict]:
        self.read_left_out()
        self.read_python()
        self.read_sql()
        self.read_bodies()
        self.read_templates()
        self.read_static()
        self.link()
        return sorted(self.units.values(), key=lambda unit: unit["id"])


def inventory(root: Path, commit: str | None, shown: str | None = None) -> dict:
    """The inventory of the app in root. shown is the root as the record keeps it: as it was given, not this machine's path."""
    reader = Reader(root)
    units = reader.read()
    return {"format": FORMAT, "reader": VERSION,
            "source": {"root": shown or root.as_posix(), "commit": commit, "language": "python", "framework": "flask"},
            "facts": reader.facts, "warnings": reader.warnings, "units": units}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--root", required=True, type=Path, help="the folder of the app's source")
    parser.add_argument("--out", type=Path, help="the inventory file to write; standard output when not given")
    parser.add_argument("--commit", help="the commit the source is at, for the record")
    args = parser.parse_args(argv)
    if not args.root.is_dir():
        parser.error(f"{args.root} is not a folder")
    read = inventory(args.root.resolve(), args.commit, args.root.as_posix())
    for warning in read["warnings"]:
        print(f"warning: {warning}", file=sys.stderr)
    text = json.dumps(read, indent=2, ensure_ascii=False) + "\n"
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
