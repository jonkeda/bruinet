"""The Flask bridge part, on a WSGI app made for the test. Standard library only:

    python -m unittest discover -s packs/flask-to-axum/bridges/flask/tests

These hold what the conformance suite cannot ask a running app: the gate, the answer to another
machine, and what is kept. The protocol itself is checked by `bruinet bridge check`.
"""

from __future__ import annotations

import io
import json
import sys
import unittest
from pathlib import Path
from wsgiref.util import setup_testing_defaults

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import bruinet_flask_bridge as bridge  # noqa: E402


def page(environ, start_response):
    """The app: says which test it was told is running."""
    start_response("200 OK", [("Content-Type", "text/plain")])
    return [f"page for {environ.get(bridge.TEST)}".encode()]


class FakeFlask:
    def __init__(self) -> None:
        self.wsgi_app = page


def ask(app, method: str, path: str, body: dict | None = None, remote: str = "127.0.0.1", **headers: str):
    environ: dict = {}
    setup_testing_defaults(environ)
    path, _, query = path.partition("?")
    content = json.dumps(body).encode() if body is not None else b""
    environ.update({"REQUEST_METHOD": method, "PATH_INFO": path, "QUERY_STRING": query, "REMOTE_ADDR": remote,
                    "CONTENT_LENGTH": str(len(content)), "wsgi.input": io.BytesIO(content), **headers})
    seen: dict = {}

    def start_response(status, response_headers):
        seen["status"] = int(status.split()[0])
        seen["headers"] = dict(response_headers)

    text = b"".join(app(environ, start_response)).decode()
    return seen["status"], seen["headers"], text


class GateTests(unittest.TestCase):
    def test_without_the_start_variable_the_app_is_left_as_it_was(self) -> None:
        for environment in ({}, {"BRUINET_BRIDGE": "0"}, {"BRUINET_BRIDGE": "true"}, {"BRUINET_BRIDGE_KEY": "k"}):
            app = FakeFlask()
            self.assertFalse(bridge.install(app, environment=environment))
            self.assertIs(page, app.wsgi_app)

    def test_with_it_the_bridge_is_in_front(self) -> None:
        app = FakeFlask()
        self.assertTrue(bridge.install(app, environment={"BRUINET_BRIDGE": "1"}))
        status, headers, text = ask(app.wsgi_app, "GET", "/_bruinet")
        self.assertEqual((200, "application/json", "no-store"), (status, headers["Content-Type"], headers["Cache-Control"]))
        self.assertEqual({"protocol": 1, "bridge": "flask", "side": "old", "seeds": [],
                          "verbs": [{"name": "describe", "kind": "read"}, {"name": "test", "kind": "read"}, {"name": "requests", "kind": "read"}]},
                         json.loads(text))

    def test_it_says_that_its_app_is_the_old_one_of_the_pair(self) -> None:
        # Whatever the app calls its bridge: this part is in the Flask app, and that is the old side.
        for app in (bridge.Bridge(page), bridge.Bridge(page, name="microblog", seeds={"empty": lambda: None})):
            self.assertEqual("old", json.loads(ask(app, "GET", "/_bruinet")[2])["side"])

    def test_without_a_key_another_machine_is_refused(self) -> None:
        app = bridge.Bridge(page)
        self.assertEqual(403, ask(app, "GET", "/_bruinet", remote="10.0.0.7")[0])
        self.assertEqual(200, ask(app, "GET", "/_bruinet", remote="::1")[0])
        # The app's own pages are not the bridge's to refuse.
        self.assertEqual(200, ask(app, "GET", "/", remote="10.0.0.7")[0])

    def test_with_a_key_only_the_key_opens_it_from_anywhere(self) -> None:
        app = bridge.Bridge(page, key="k1")
        self.assertEqual(401, ask(app, "GET", "/_bruinet")[0])
        self.assertEqual(401, ask(app, "GET", "/_bruinet", HTTP_X_BRUINET_KEY="k2")[0])
        self.assertEqual(200, ask(app, "GET", "/_bruinet", remote="10.0.0.7", HTTP_X_BRUINET_KEY="k1")[0])


class VerbTests(unittest.TestCase):
    def setUp(self) -> None:
        self.loaded: list[str] = []
        self.app = bridge.Bridge(page, seeds={"empty": lambda: self.loaded.append("empty"), "broken": self.fail_to_load})

    @staticmethod
    def fail_to_load() -> None:
        raise RuntimeError("the table is locked")

    def test_the_test_name_reaches_the_app_and_is_recorded(self) -> None:
        self.assertEqual("page for t1", ask(self.app, "GET", "/create?title=secret", HTTP_X_BRUINET_TEST="t1")[2])
        self.assertEqual("page for t1", ask(self.app, "POST", "/create", HTTP_COOKIE="a=b; bruinet-test=t1")[2])
        self.assertEqual("page for None", ask(self.app, "GET", "/")[2])
        ask(self.app, "GET", "/_bruinet/test", HTTP_X_BRUINET_TEST="t1")

        status, _, text = ask(self.app, "GET", "/_bruinet/requests?test=t1")
        self.assertEqual((200, {"test": "t1", "requests": [{"method": "GET", "path": "/create"}, {"method": "POST", "path": "/create"}]}),
                         (status, json.loads(text)))
        self.assertEqual([], json.loads(ask(self.app, "GET", "/_bruinet/requests?test=t2")[2])["requests"])
        self.assertEqual(400, ask(self.app, "GET", "/_bruinet/requests")[0])

    def test_the_header_comes_before_the_cookie(self) -> None:
        text = ask(self.app, "GET", "/_bruinet/test", HTTP_X_BRUINET_TEST="h", HTTP_COOKIE="bruinet-test=c")[2]
        self.assertEqual({"test": "h"}, json.loads(text))
        self.assertEqual({"test": None}, json.loads(ask(self.app, "GET", "/_bruinet/test", HTTP_COOKIE="broken;;=")[2]))

    def test_the_cookie_is_read_as_every_part_reads_it(self) -> None:
        for line, name in (('bruinet-test="a b"', "a b"), ("x[y]=1; bruinet-test=zz", "zz"), ("bruinet-test=", None),
                           ('bruinet-test=""', None), ("not-bruinet-test=x", None)):
            self.assertEqual({"test": name}, json.loads(ask(self.app, "GET", "/_bruinet/test", HTTP_COOKIE=line)[2]), line)

    def test_a_path_is_recorded_as_it_was_sent(self) -> None:
        # What a server gives the app is the decoded path; the request's own line where it has it.
        ask(self.app, "GET", "/a b/\u00c3\u00a9", HTTP_X_BRUINET_TEST="decoded")
        ask(self.app, "GET", "/a b", HTTP_X_BRUINET_TEST="raw", RAW_URI="/a%20b?x=1")
        ask(self.app, "GET", "/a b", HTTP_X_BRUINET_TEST="request", REQUEST_URI="/a%20b")
        self.assertEqual([{"method": "GET", "path": "/a%20b/%C3%A9"}], self.app.records["decoded"])
        self.assertEqual([{"method": "GET", "path": "/a%20b"}], self.app.records["raw"])
        self.assertEqual([{"method": "GET", "path": "/a%20b"}], self.app.records["request"])

    def test_only_so_much_is_kept(self) -> None:
        for number in range(bridge.TESTS_KEPT + 5):
            self.app.record(f"t{number}", "GET", "/")
        for _ in range(bridge.REQUESTS_KEPT + 5):
            self.app.record("busy", "GET", "/")
        self.assertEqual(bridge.TESTS_KEPT, len(self.app.records))
        self.assertNotIn("t0", self.app.records)
        self.assertEqual(bridge.REQUESTS_KEPT, len(self.app.records["busy"]))

    def test_a_reset_loads_the_seed_it_names(self) -> None:
        self.assertEqual((200, {"seed": "empty"}), self.reset({"seed": "empty"}))
        self.assertEqual(["empty"], self.loaded)

    def test_a_reset_that_cannot_be_done_is_refused_with_the_reason(self) -> None:
        self.assertEqual(405, ask(self.app, "GET", "/_bruinet/state/reset")[0])
        self.assertEqual(400, self.reset({})[0])
        self.assertEqual(400, self.reset({"seed": 7})[0])
        status, said = self.reset({"seed": "winter"})
        self.assertEqual((400, "There is no seed 'winter': the seeds are empty, broken."), (status, said["error"]))
        status, said = self.reset({"seed": "broken"})
        self.assertEqual((500, "The seed 'broken' could not be loaded: the table is locked"), (status, said["error"]))
        self.assertEqual([], self.loaded)

    def test_a_bridge_without_seeds_has_no_reset(self) -> None:
        plain = bridge.Bridge(page)
        self.assertEqual(404, ask(plain, "POST", "/_bruinet/state/reset", {"seed": "empty"})[0])

    def test_a_bridge_whose_app_gave_a_clock_sets_it_and_puts_the_real_one_back(self) -> None:
        told: list[int | None] = []
        app = bridge.Bridge(page, clock=told.append)
        verbs = json.loads(ask(app, "GET", "/_bruinet")[2])["verbs"]
        self.assertEqual({"name": "state.clock", "kind": "change"}, verbs[-1])
        self.assertNotIn("state.reset", [verb["name"] for verb in verbs])

        status, headers, text = ask(app, "POST", "/_bruinet/state/clock", {"unix": 1796211922})
        self.assertEqual((200, "no-store", {"unix": 1796211922}), (status, headers["Cache-Control"], json.loads(text)))
        self.assertEqual((200, {"unix": 0}), self.clock(app, {"unix": 0}))
        self.assertEqual((200, {"unix": None}), self.clock(app, {"unix": None}))
        self.assertEqual([1796211922, 0, None], told)

    def test_a_clock_that_cannot_be_set_is_refused_with_the_reason(self) -> None:
        told: list[int | None] = []
        app = bridge.Bridge(page, clock=told.append)
        self.assertEqual(405, ask(app, "GET", "/_bruinet/state/clock")[0])
        for body in ({}, {"unix": "1796211922"}, {"unix": -1}, {"unix": 1.5}, {"unix": 1.0}, {"unix": True}, {"unix": [1]}, {"unix": 2 ** 64},
                     {"seconds": 1}, [1], "text"):
            status, said = self.clock(app, body)
            self.assertEqual((400, True), (status, bool(said["error"])), body)
        not_json = {"wsgi.input": io.BytesIO(b"{not json"), "CONTENT_LENGTH": "9"}
        status, _, text = ask(app, "POST", "/_bruinet/state/clock", **not_json)
        self.assertEqual((400, "The body is not JSON."), (status, json.loads(text)["error"]))
        self.assertEqual(400, ask(app, "POST", "/_bruinet/state/clock")[0])
        self.assertEqual([], told)

        def stuck(unix: int | None) -> None:
            raise RuntimeError("the clock is stuck")

        status, said = self.clock(bridge.Bridge(page, clock=stuck), {"unix": 1})
        self.assertEqual((500, "The clock could not be set: the clock is stuck"), (status, said["error"]))

    def test_a_bridge_whose_app_gave_no_clock_has_no_clock_verb(self) -> None:
        self.assertEqual(404, ask(self.app, "POST", "/_bruinet/state/clock", {"unix": 1})[0])
        self.assertEqual(404, ask(self.app, "GET", "/_bruinet/state/clock")[0])
        self.assertNotIn("state.clock", [verb["name"] for verb in json.loads(ask(self.app, "GET", "/_bruinet")[2])["verbs"]])

    def test_install_passes_the_clock_on(self) -> None:
        told: list[int | None] = []
        app = FakeFlask()
        self.assertTrue(bridge.install(app, environment={"BRUINET_BRIDGE": "1"}, clock=told.append))
        self.assertEqual(200, ask(app.wsgi_app, "POST", "/_bruinet/state/clock", {"unix": 7})[0])
        self.assertEqual([7], told)

    @staticmethod
    def clock(app, body):
        status, _, text = ask(app, "POST", "/_bruinet/state/clock", body)
        return status, json.loads(text)

    def test_what_is_no_verb_and_what_is_asked_the_wrong_way(self) -> None:
        status, _, text = ask(self.app, "GET", "/_bruinet/nothing")
        self.assertEqual((404, "The bridge has no verb at /_bruinet/nothing."), (status, json.loads(text)["error"]))
        self.assertEqual(405, ask(self.app, "POST", "/_bruinet/test", {})[0])
        # An address that only starts the same is the app's own.
        self.assertEqual("page for None", ask(self.app, "GET", "/_bruinetted")[2])

    def reset(self, body: dict):
        status, _, text = ask(self.app, "POST", "/_bruinet/state/reset", body)
        return status, json.loads(text)


if __name__ == "__main__":
    unittest.main()
