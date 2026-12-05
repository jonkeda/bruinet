"""Bruinet's app bridge for a Flask app, or any WSGI app: the part inside the app under test.

The protocol is Bruinet's `docs/migrate/app-bridge.md`. This file is the whole part: standard
library only, so it adds no package to the app.

    from bruinet_flask_bridge import install

    install(app, seeds={"empty": load_nothing, "default": load_the_seed_data})

An app that reads a clock gives a function that sets it, and the bridge then answers `state.clock`:

    install(app, seeds=..., clock=set_the_clock)    # set_the_clock(1796211922), set_the_clock(None)

Three things keep it out of production:

- it is not part of the app: a test start puts it in, as above, and production never imports it;
- `install` does nothing unless the app was started with `BRUINET_BRIDGE=1`;
- with `BRUINET_BRIDGE_KEY` set, every request to it needs that key; without one, only a request
  from this machine is answered.
"""

from __future__ import annotations

import hmac
import json
import os
import threading
from collections import OrderedDict
from typing import Callable, Iterable, Mapping
from urllib.parse import parse_qs, quote

BASE = "/_bruinet"
PROTOCOL = 1

# Which app of a migration this part is in: Flask is the old side of the pair.
SIDE = "old"
TEST_HEADER = "HTTP_X_BRUINET_TEST"
TEST_COOKIE = "bruinet-test"
KEY_HEADER = "HTTP_X_BRUINET_KEY"

# Where the running test's name is for the rest of the request: `environ[TEST]`.
TEST = "bruinet.test"

# The newest tests are kept, and so many requests of each.
TESTS_KEPT = 200
REQUESTS_KEPT = 1000

STATUS = {200: "200 OK", 400: "400 Bad Request", 401: "401 Unauthorized", 403: "403 Forbidden",
          404: "404 Not Found", 405: "405 Method Not Allowed", 500: "500 Internal Server Error"}

Seeds = Mapping[str, Callable[[], None]]

# The app's own way to make its clock stand still at a second since 1970, or, with None, to put
# the real clock back. The bridge knows nothing of the app's clock but this.
Clock = Callable[[int | None], None]


def active(environment: Mapping[str, str] = os.environ) -> bool:
    """Whether the app was started for a test run."""
    return environment.get("BRUINET_BRIDGE") == "1"


def install(app, seeds: Seeds | None = None, name: str = "flask", environment: Mapping[str, str] = os.environ,
            clock: Clock | None = None) -> bool:
    """Puts the bridge in front of a Flask app, when the app was started with BRUINET_BRIDGE=1.
    Says whether it did. Without that start the app is left exactly as it was."""
    if not active(environment):
        return False
    app.wsgi_app = Bridge(app.wsgi_app, seeds, name, environment.get("BRUINET_BRIDGE_KEY"), clock)
    return True


def test_of(environ: Mapping[str, object]) -> str | None:
    """The name of the running test a request carries: the header first, then the cookie."""
    header = environ.get(TEST_HEADER)
    if header:
        return str(header)
    # Read as the protocol says and as every part does: the pairs between `;`, the value as it
    # is but for one pair of quotes around it. Not with a cookie parser, which gives up on the
    # whole line at a name it does not like.
    for pair in str(environ.get("HTTP_COOKIE") or "").split(";"):
        name, found, value = pair.strip().partition("=")
        if found and name == TEST_COOKIE:
            if len(value) >= 2 and value[0] == value[-1] == '"':
                value = value[1:-1]
            return value or None
    return None


def path_as_sent(environ: Mapping[str, object]) -> str:
    """The path with its escapes, without the query. A server gives the request's own line
    where it can (`RAW_URI`, `REQUEST_URI`); otherwise the decoded path is escaped again."""
    for name in ("RAW_URI", "REQUEST_URI"):
        sent = str(environ.get(name) or "")
        if sent.startswith("/"):
            return sent.split("?", 1)[0]
    return quote(str(environ.get("PATH_INFO") or "/").encode("latin-1"), safe="/")


class Bridge:
    """WSGI middleware: answers the bridge's verbs and records every other request under the
    name of the test it carries."""

    def __init__(self, app, seeds: Seeds | None = None, name: str = "flask", key: str | None = None,
                 clock: Clock | None = None) -> None:
        self.app = app
        self.seeds = dict(seeds or {})
        self.clock = clock
        self.name = name
        self.key = key or None
        self.lock = threading.Lock()
        self.records: OrderedDict[str, list[dict[str, str]]] = OrderedDict()

    def __call__(self, environ, start_response) -> Iterable[bytes]:
        path = environ.get("PATH_INFO") or "/"
        test = test_of(environ)
        if path != BASE and not path.startswith(BASE + "/"):
            if test is not None:
                environ[TEST] = test
                self.record(test, environ.get("REQUEST_METHOD", "GET"), path_as_sent(environ))
            return self.app(environ, start_response)

        status, body = self.answer(environ, path[len(BASE):], test)
        content = json.dumps(body).encode("utf-8")
        start_response(STATUS[status], [("Content-Type", "application/json"), ("Cache-Control", "no-store"),
                                        ("Content-Length", str(len(content)))])
        return [content]

    def record(self, test: str, method: str, path: str) -> None:
        """The method and the path, and nothing else of the request."""
        with self.lock:
            requests = self.records.setdefault(test, [])
            self.records.move_to_end(test)
            if len(requests) < REQUESTS_KEPT:
                requests.append({"method": method, "path": path})
            while len(self.records) > TESTS_KEPT:
                self.records.popitem(last=False)

    def answer(self, environ, verb: str, test: str | None) -> tuple[int, dict]:
        refused = self.refuse(environ)
        if refused is not None:
            return refused
        method = environ.get("REQUEST_METHOD", "GET")
        if verb == "":
            return self.read(method, self.describe)
        if verb == "/test":
            return self.read(method, lambda: (200, {"test": test}))
        if verb == "/requests":
            return self.read(method, lambda: self.requests(environ))
        if verb == "/state/reset" and self.seeds:
            if method != "POST":
                return 405, {"error": "state.reset is a change: ask it with POST."}
            return self.reset(environ)
        if verb == "/state/clock" and self.clock is not None:
            if method != "POST":
                return 405, {"error": "state.clock is a change: ask it with POST."}
            return self.set_clock(environ)
        return 404, {"error": f"The bridge has no verb at {BASE}{verb}."}

    def refuse(self, environ) -> tuple[int, dict] | None:
        if self.key is not None:
            given = str(environ.get(KEY_HEADER) or "")
            if not hmac.compare_digest(given.encode("utf-8"), self.key.encode("utf-8")):
                return 401, {"error": "The bridge's key is missing or wrong (X-Bruinet-Key)."}
            return None
        if str(environ.get("REMOTE_ADDR") or "") not in ("127.0.0.1", "::1"):
            return 403, {"error": "A bridge without a key answers this machine only. Start the app with BRUINET_BRIDGE_KEY."}
        return None

    @staticmethod
    def read(method: str, answer: Callable[[], tuple[int, dict]]) -> tuple[int, dict]:
        if method != "GET":
            return 405, {"error": "This verb is a read: ask it with GET."}
        return answer()

    def describe(self) -> tuple[int, dict]:
        verbs = [{"name": "describe", "kind": "read"}, {"name": "test", "kind": "read"}, {"name": "requests", "kind": "read"}]
        if self.seeds:
            verbs.append({"name": "state.reset", "kind": "change"})
        if self.clock is not None:
            verbs.append({"name": "state.clock", "kind": "change"})
        return 200, {"protocol": PROTOCOL, "bridge": self.name, "side": SIDE, "verbs": verbs, "seeds": list(self.seeds)}

    def requests(self, environ) -> tuple[int, dict]:
        asked = parse_qs(str(environ.get("QUERY_STRING") or "")).get("test")
        if not asked:
            return 400, {"error": "Say which test: ?test=<name>."}
        with self.lock:
            return 200, {"test": asked[0], "requests": list(self.records.get(asked[0], []))}

    @staticmethod
    def sent(environ):
        """The JSON a change was sent; `{}` for no body. Raises ValueError for what is not JSON."""
        try:
            length = int(environ.get("CONTENT_LENGTH") or 0)
            return json.loads(environ["wsgi.input"].read(length) or b"{}") if length else {}
        except KeyError as error:
            raise ValueError(str(error)) from error

    def reset(self, environ) -> tuple[int, dict]:
        try:
            sent = self.sent(environ)
        except ValueError:
            return 400, {"error": "The body is not JSON."}
        seed = sent.get("seed") if isinstance(sent, dict) else None
        if not isinstance(seed, str) or not seed:
            return 400, {"error": f"Name a seed: one of {', '.join(self.seeds)}."}
        if seed not in self.seeds:
            return 400, {"error": f"There is no seed '{seed}': the seeds are {', '.join(self.seeds)}."}
        try:
            self.seeds[seed]()
        except Exception as error:  # noqa: BLE001 - whatever the app's own code raised is the answer
            return 500, {"error": f"The seed '{seed}' could not be loaded: {error}"}
        return 200, {"seed": seed}

    def set_clock(self, environ) -> tuple[int, dict]:
        try:
            sent = self.sent(environ)
        except ValueError:
            return 400, {"error": "The body is not JSON."}
        if not isinstance(sent, dict) or "unix" not in sent:
            return 400, {"error": "Say the second: {\"unix\": <seconds since 1970>}, or null for the real clock."}
        unix = sent["unix"]
        # A whole number, as JSON writes one: not true, not 1.0, not "1". And one that every part
        # can hold: the axum part's is 64 bits.
        if unix is not None and (type(unix) is not int or not 0 <= unix < 2 ** 64):
            return 400, {"error": "unix is a whole number of seconds since 1970, not below 0, or null."}
        try:
            self.clock(unix)
        except Exception as error:  # noqa: BLE001 - whatever the app's own code raised is the answer
            return 500, {"error": f"The clock could not be set: {error}"}
        return 200, {"unix": unix}
