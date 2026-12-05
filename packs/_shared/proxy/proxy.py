"""The proxy in front of both apps: one address for the user, and a table that says which app
answers which address.

A switch is one line in the route table, and undoing it is the same line. The table is read
again when it changes, so a switch needs no restart. Standard library only.

    python proxy.py --routes <the migration's routes.md> --name <the app's name>
                    --patterns <the pack's proxy/patterns.py>
                    --port 5002 --old http://127.0.0.1:5000 --new http://127.0.0.1:5001

The route table is the migration's own, and whoever starts the proxy says where it is. An
address is written in it as the old app's route writes it, and the pack of the old app's
technology says how such an address is matched: its `proxy/patterns.py` has a function
`pattern(address)` that gives the pattern, and with it whether case counts. Without one, an
address is matched as it is written. The proxy knows no technology's form itself. One row may
have the address `*`: the app for every address no other row matches. Without that row it is
the old app.

What it is not: a production proxy. It holds one request per thread and reads every body whole.
It is here so that a migration's steps can be taken and undone.
"""

from __future__ import annotations

import argparse
import http.client
import importlib.util
import json
import re
import sys
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import Callable
from urllib.parse import unquote, urlsplit

# The address of the one row for every address no other row matches.
REST = "*"

# Headers that belong to one connection and are not passed on (RFC 9110, 7.6.1).
HOP_BY_HOP = {"connection", "keep-alive", "proxy-authenticate", "proxy-authorization", "te",
              "trailer", "transfer-encoding", "upgrade", "content-length"}

# A path only a test run may ask an app for directly. Never through the front door.
RESERVED = "/_bruinet"

# The proxy's own path, answered only in a test run: where the apps behind it are.
OWN = "/_migration"


# How a pack turns an address of the table into the pattern a path is matched with.
Pattern = Callable[[str], "re.Pattern[str]"]


class RouteTableError(Exception):
    """The table cannot be read as a route table."""


def literal(address: str) -> re.Pattern[str]:
    """An address matched as it is written, case and all: the form when no pack gives one."""
    return re.compile(re.escape(address) + r"\Z")


def load_patterns(file: Path) -> Pattern:
    """The function `pattern` of a pack's `proxy/patterns.py`."""
    spec = importlib.util.spec_from_file_location(f"patterns_{abs(hash(str(file)))}", file)
    if spec is None or spec.loader is None:
        raise RouteTableError(f"{file} cannot be loaded")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module.pattern


def is_reserved(path: str) -> bool:
    """A path under `/_bruinet`, in any case: an app that matches without regard to case would
    take `/_BRUINET` as its bridge's path."""
    lower = path.lower()
    return lower == RESERVED or lower.startswith(RESERVED + "/")


def read_routes(text: str, apps: set[str], pattern: Pattern = literal) -> list[tuple[str, re.Pattern[str], str]]:
    """The rows of the first table with the columns Address and App. A row names an address as
    the old app's route does and the app that answers it. The row `*`, of which there is at
    most one, comes last wherever it is written: it is asked when no other row matches."""
    routes = []
    rest = None
    columns = None
    for number, line in enumerate(text.splitlines(), start=1):
        if not line.startswith("|"):
            if columns is not None and routes:
                break
            columns = None
            continue
        cells = [cell.strip() for cell in line.strip().strip("|").split("|")]
        if columns is None:
            columns = [cell.lower() for cell in cells]
            continue
        if all(set(cell) <= set("-: ") for cell in cells):
            continue
        if "address" not in columns or "app" not in columns:
            continue
        address = cells[columns.index("address")].strip("`")
        app = cells[columns.index("app")].strip("`")
        if app not in apps:
            raise RouteTableError(f"line {number}: the app '{app}' is not one of {sorted(apps)}")
        if address == REST:
            if rest is not None:
                raise RouteTableError(f"line {number}: the address '{address}' is in the table twice")
            rest = (address, re.compile(""), app)
            continue
        if not address.startswith("/"):
            raise RouteTableError(f"line {number}: the address '{address}' does not start with /")
        if any(address == known for known, _, _ in routes):
            raise RouteTableError(f"line {number}: the address '{address}' is in the table twice")
        routes.append((address, pattern(address), app))
    if rest is not None:
        routes.append(rest)
    if not routes:
        raise RouteTableError("no table with the columns Address and App")
    return routes


class Table:
    """The route table of a file, read again when the file changed. A table that cannot be read
    keeps the last good one in use, and says so."""

    def __init__(self, path: Path, apps: set[str], default: str, pattern: Pattern = literal) -> None:
        self.path, self.apps, self.default, self.pattern = path, apps, default, pattern
        self.lock = threading.Lock()
        self.stamp = None
        self.routes = read_routes(path.read_text(encoding="utf-8"), apps, pattern)
        self.stamp = path.stat().st_mtime_ns

    def app_for(self, path: str) -> tuple[str, str]:
        """The app that answers a path, and the row that says so."""
        with self.lock:
            try:
                stamp = self.path.stat().st_mtime_ns
                if stamp != self.stamp:
                    self.stamp = stamp
                    self.routes = read_routes(self.path.read_text(encoding="utf-8"), self.apps, self.pattern)
                    print(f" * proxy: read {self.path.name} again", flush=True)
            except (RouteTableError, OSError) as error:
                # Also a file that is gone for a moment while an editor saves it.
                print(f" * proxy: {self.path.name} not used, {error}", file=sys.stderr, flush=True)
            for address, matches, app in self.routes:
                if matches.match(path):
                    return app, address
        # Not in the table, and the table has no row `*`: the old app answers, also with its own
        # "not found".
        return self.default, "-"


def make_handler(table: Table, apps: dict[str, str], tell: bool = False):
    class Handler(BaseHTTPRequestHandler):
        protocol_version = "HTTP/1.1"

        def forward(self) -> None:
            # The path as an app will read it: an app decodes `%5F` to `_` before it looks, so
            # the proxy decides on the decoded path too. Otherwise `/%5Fbruinet` would pass, and
            # `/%63reate` would walk around a switch of `/create`.
            path = unquote(urlsplit(self.path).path)
            # A run of slashes is one slash to both apps (the new app by D-013): `//create` is
            # `/create`, and `/auth//login` is sent on to `/auth/login` by whichever app has it.
            path = re.sub(r"/{2,}", "/", path)
            if is_reserved(path):
                self.answer(404, "text/plain; charset=utf-8", b"Not found.\n", "proxy", "-")
                return

            if tell and path == OWN and self.command == "GET":
                # A test run asks each app's bridge at the app's own address, so it must know them.
                self.answer(200, "application/json", json.dumps({"apps": apps}).encode(), "proxy", "-")
                return

            app, row = table.app_for(path)
            target = urlsplit(apps[app])
            try:
                body = self.body()
            except ValueError as error:
                self.close_connection = True
                self.answer(400, "text/plain; charset=utf-8", f"The request's body cannot be read: {error}\n".encode(), "proxy", "-")
                return

            connection = http.client.HTTPConnection(target.hostname, target.port, timeout=30)
            try:
                connection.putrequest(self.command, self.path, skip_host=True, skip_accept_encoding=True)
                # Every header as it came, also one that is there twice. The Host stays the
                # proxy's, so an address an app writes points back here.
                for name, value in self.headers.items():
                    if name.lower() not in HOP_BY_HOP:
                        connection.putheader(name, value)
                connection.putheader("X-Forwarded-For", self.client_address[0])
                if body is not None:
                    connection.putheader("Content-Length", str(len(body)))
                connection.endheaders(body)
                answer = connection.getresponse()
                content = answer.read()
            except (OSError, http.client.HTTPException) as error:
                self.answer(502, "text/plain; charset=utf-8", f"The {app} app did not answer: {error}\n".encode(), app, row)
                return
            finally:
                connection.close()

            # The app's own Server and Date go through; the proxy adds none of its own.
            self.send_response_only(answer.status, answer.reason)
            for name, value in answer.getheaders():
                if name.lower() not in HOP_BY_HOP:
                    self.send_header(name, value)
            # A response to HEAD says how long the page would be, and sends none of it. An answer
            # that has no body by its status (not modified, no content) gets no length at all.
            said = answer.getheader("Content-Length")
            if self.command == "HEAD" and said:
                self.send_header("Content-Length", said)
            elif not (answer.status in (204, 304) or answer.status < 200) or said:
                self.send_header("Content-Length", said if answer.status in (204, 304) and said else str(len(content)))
            self.send_header("X-Migration-App", app)
            self.send_header("X-Migration-Route", row)
            self.end_headers()
            if self.command != "HEAD":
                self.wfile.write(content)

        def body(self) -> bytes | None:
            """The request's body, whole: by its length, or put together from chunks."""
            if "chunked" in (self.headers.get("Transfer-Encoding") or "").lower():
                parts = []
                while True:
                    size = int(self.rfile.readline(64).split(b";")[0].strip() or b"x", 16)
                    if size == 0:
                        # The trailers, to the empty line that ends them.
                        while self.rfile.readline(8192).strip():
                            pass
                        return b"".join(parts)
                    parts.append(self.rfile.read(size))
                    self.rfile.readline(8)
            said = self.headers.get("Content-Length")
            if said is None:
                return None
            length = int(said)
            if length < 0:
                raise ValueError("a length below zero")
            return self.rfile.read(length)

        def answer(self, status: int, kind: str, content: bytes, app: str, row: str) -> None:
            self.send_response(status)
            self.send_header("Content-Type", kind)
            self.send_header("Content-Length", str(len(content)))
            self.send_header("X-Migration-App", app)
            self.send_header("X-Migration-Route", row)
            self.end_headers()
            if self.command != "HEAD":
                self.wfile.write(content)

        do_GET = do_POST = do_HEAD = do_OPTIONS = do_PUT = do_DELETE = do_PATCH = forward

        def log_message(self, *_) -> None:
            pass

    return Handler


def make_server(port: int, apps: dict[str, str], routes: Path, default: str = "old", tell: bool = False,
                pattern: Pattern = literal) -> ThreadingHTTPServer:
    """The proxy on a port of 127.0.0.1, not yet serving. `apps` gives each app's name its
    address, `routes` is the migration's route table, and `pattern` is the pack's form of its
    addresses. With `tell`, for a test run, it says at /_migration where the apps are."""
    table = Table(routes, set(apps), default, pattern)
    server = ThreadingHTTPServer(("127.0.0.1", port), make_handler(table, apps, tell))
    server.daemon_threads = True
    return server


def line(port: int, name: str | None = None, host: str = "127.0.0.1") -> str:
    """The line that says the proxy serves, with the name of the app it stands in front of. An
    app that answers only to a name is reached by that name: `host`."""
    return f" * {name + ' (proxy)' if name else 'proxy'} on http://{host}:{port}"


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--port", type=int, default=5002)
    parser.add_argument("--old", default="http://127.0.0.1:5000")
    parser.add_argument("--new", default="http://127.0.0.1:5001")
    parser.add_argument("--routes", type=Path, required=True, help="the migration's route table")
    parser.add_argument("--name", help="the app's name, for the line the proxy prints")
    parser.add_argument("--patterns", type=Path, help="the pack's proxy/patterns.py: how an address of the table is matched")
    args = parser.parse_args()
    try:
        pattern = load_patterns(args.patterns) if args.patterns else literal
        server = make_server(args.port, {"old": args.old, "new": args.new}, args.routes, pattern=pattern)
    except RouteTableError as error:
        sys.exit(f"{args.routes}: {error}")
    print(line(args.port, args.name), flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
