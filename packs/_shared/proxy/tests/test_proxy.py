"""The proxy, on two small apps made for the test, with a form of addresses of the tests' own:
`<n>` is a number and `<rest>` the rest of the path. A pack's own form is tested in the pack.
Standard library only:

    python -m unittest discover -s packs/_shared/proxy/tests

from Bruinet's root.
"""

from __future__ import annotations

import http.client
import json
import os
import re
import sys
import tempfile
import threading
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import proxy  # noqa: E402


def form(address: str) -> re.Pattern[str]:
    """The tests' own form of an address, as a pack would give one."""
    return re.compile(re.escape(address).replace(re.escape("<n>"), r"\d+").replace(re.escape("<rest>"), r".+") + r"\Z")


def without_case(address: str) -> re.Pattern[str]:
    """The same form, matched without regard to case, as a pack for such apps gives it."""
    return re.compile(form(address).pattern, re.IGNORECASE)

TABLE = """# Routes

Some words first.

| Address | App | Unit |
|---|---|---|
| `/` | old | index |
| `/hello` | new | hello |
| `/<n>/update` | new | update |
| `/static/<rest>` | old | static |
"""

# The one row a table may have for every address no other row matches.
STAR = "| `*` | new | not_found |\n"


def app(name: str) -> ThreadingHTTPServer:
    """An app that says who it is and what it was asked."""

    class Handler(BaseHTTPRequestHandler):
        protocol_version = "HTTP/1.1"

        def answer(self) -> None:
            length = int(self.headers.get("Content-Length") or 0)
            sent = self.rfile.read(length).decode() if length else ""
            if "chunked" in (self.headers.get("Transfer-Encoding") or ""):
                sent = "the app got chunks"
            if self.path == "/unchanged":
                self.send_response(304)
                self.send_header("ETag", '"v1"')
                self.end_headers()
                return
            if self.path == "/redirect":
                self.send_response(302)
                self.send_header("Location", "/")
                self.send_header("Set-Cookie", "session=abc; HttpOnly; Path=/")
                self.send_header("Set-Cookie", "other=1; Path=/")
                self.send_header("Content-Length", "0")
                self.end_headers()
                return
            text = (f"{name} {self.command} {self.path} host={self.headers.get('Host')} cookie={self.headers.get('Cookie')} body={sent}"
                    f" accepts={self.headers.get_all('X-Twice')}")
            content = text.encode()
            self.send_response(404 if self.path == "/missing" else 200)
            self.send_header("Content-Type", "text/plain; charset=utf-8")
            self.send_header("Content-Length", str(len(content)))
            self.end_headers()
            if self.command != "HEAD":
                self.wfile.write(content)

        do_GET = do_POST = do_HEAD = answer

        def log_message(self, *_) -> None:
            pass

    server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    server.daemon_threads = True
    threading.Thread(target=server.serve_forever, daemon=True).start()
    return server


class ProxyTests(unittest.TestCase):
    def setUp(self) -> None:
        self.old, self.new = app("old"), app("new")
        self.folder = tempfile.TemporaryDirectory()
        self.routes = Path(self.folder.name) / "routes.md"
        self.routes.write_text(TABLE, encoding="utf-8")
        apps = {name: f"http://127.0.0.1:{server.server_address[1]}" for name, server in (("old", self.old), ("new", self.new))}
        self.proxy = proxy.make_server(0, apps, self.routes, pattern=form)
        threading.Thread(target=self.proxy.serve_forever, daemon=True).start()

    def tearDown(self) -> None:
        for server in (self.proxy, self.old, self.new):
            server.shutdown()
            server.server_close()
        self.folder.cleanup()

    def ask(self, method: str, path: str, body: str | None = None, headers: dict | None = None):
        connection = http.client.HTTPConnection("127.0.0.1", self.proxy.server_address[1], timeout=10)
        try:
            connection.request(method, path, body=body, headers=headers or {})
            answer = connection.getresponse()
            return answer.status, dict(answer.getheaders()), answer.read().decode()
        finally:
            connection.close()

    def test_an_address_goes_to_the_app_its_row_names(self) -> None:
        self.assertTrue(self.ask("GET", "/")[2].startswith("old GET /"))
        self.assertTrue(self.ask("GET", "/hello")[2].startswith("new GET /hello"))
        self.assertTrue(self.ask("GET", "/12/update")[2].startswith("new GET /12/update"))
        self.assertTrue(self.ask("GET", "/static/css/site.css")[2].startswith("old "))

    def test_the_answer_says_which_app_and_which_row(self) -> None:
        _, headers, _ = self.ask("GET", "/7/update?next=1")
        self.assertEqual(("new", "/<n>/update"), (headers["X-Migration-App"], headers["X-Migration-Route"]))

    def test_an_address_that_is_not_in_the_table_goes_to_the_old_app(self) -> None:
        status, headers, text = self.ask("GET", "/missing")
        self.assertEqual((404, "old", "-"), (status, headers["X-Migration-App"], headers["X-Migration-Route"]))
        self.assertTrue(text.startswith("old "))
        # A number is asked for, so a word does not match the row.
        self.assertTrue(self.ask("GET", "/twelve/update")[2].startswith("old "))

    def test_the_query_the_body_the_cookie_and_the_host_are_passed_on(self) -> None:
        _, _, text = self.ask("POST", "/hello?a=1", body="title=x", headers={"Cookie": "session=abc", "Content-Type": "application/x-www-form-urlencoded"})
        self.assertIn("POST /hello?a=1", text)
        self.assertIn("cookie=session=abc", text)
        self.assertIn("body=title=x", text)
        self.assertIn(f"host=127.0.0.1:{self.proxy.server_address[1]}", text)

    def test_a_redirect_and_its_cookie_come_back_as_the_app_sent_them(self) -> None:
        connection = http.client.HTTPConnection("127.0.0.1", self.proxy.server_address[1], timeout=10)
        try:
            connection.request("GET", "/redirect")
            answer = connection.getresponse()
            answer.read()
            # Both cookies, each in a header of its own.
            cookies = [value for name, value in answer.getheaders() if name == "Set-Cookie"]
            self.assertEqual((302, "/", ["session=abc; HttpOnly; Path=/", "other=1; Path=/"]),
                             (answer.status, answer.getheader("Location"), cookies))
        finally:
            connection.close()

    def test_the_server_and_date_are_the_apps_own_once(self) -> None:
        connection = http.client.HTTPConnection("127.0.0.1", self.proxy.server_address[1], timeout=10)
        try:
            connection.request("GET", "/")
            answer = connection.getresponse()
            answer.read()
            names = [name.lower() for name, _ in answer.getheaders()]
        finally:
            connection.close()
        self.assertEqual((1, 1), (names.count("server"), names.count("date")))

    def test_head_gets_the_length_and_no_body(self) -> None:
        status, headers, text = self.ask("HEAD", "/")
        self.assertEqual((200, ""), (status, text))
        self.assertGreater(int(headers["Content-Length"]), 0)

    def test_a_switch_is_one_word_and_needs_no_restart(self) -> None:
        self.assertTrue(self.ask("GET", "/")[2].startswith("old "))
        self.switch(TABLE.replace("| `/` | old |", "| `/` | new |"))
        self.assertTrue(self.ask("GET", "/")[2].startswith("new "))
        self.switch(TABLE)
        self.assertTrue(self.ask("GET", "/")[2].startswith("old "))

    def test_a_table_that_cannot_be_read_keeps_the_last_good_one(self) -> None:
        self.switch(TABLE.replace("| `/hello` | new |", "| `/hello` | newer |"))
        self.assertTrue(self.ask("GET", "/hello")[2].startswith("new "))

    def test_the_test_bridge_is_not_reachable_through_the_proxy(self) -> None:
        # Also not written with escapes: an app decodes the path before it looks at it.
        for path in ("/_bruinet", "/_bruinet/state/reset", "/%5Fbruinet", "/%5fbruinet/state/reset", "/_bruine%74",
                     "/%5Fbruinet/requests?test=t", "/_bruinet?x=1"):
            status, headers, _ = self.ask("POST", path, body="{}")
            self.assertEqual((404, "proxy"), (status, headers["X-Migration-App"]), path)
        # Only that path: an address that merely starts the same is an app's own.
        self.assertTrue(self.ask("GET", "/_bruinetted")[2].startswith("old "))

    def test_where_the_apps_are_is_told_in_a_test_run_only(self) -> None:
        self.assertTrue(self.ask("GET", "/_migration")[2].startswith("old "))

        apps = {"old": "http://127.0.0.1:1", "new": "http://127.0.0.1:2"}
        telling = proxy.make_server(0, apps, self.routes, tell=True, pattern=form)
        threading.Thread(target=telling.serve_forever, daemon=True).start()
        try:
            connection = http.client.HTTPConnection("127.0.0.1", telling.server_address[1], timeout=10)
            connection.request("GET", "/_migration")
            answer = connection.getresponse()
            self.assertEqual((200, {"apps": apps}), (answer.status, json.loads(answer.read())))
            connection.close()
        finally:
            telling.shutdown()
            telling.server_close()

    def test_a_switch_cannot_be_walked_around_with_an_escape(self) -> None:
        status, headers, text = self.ask("GET", "/%68ello")
        self.assertEqual(("new", "/hello"), (headers["X-Migration-App"], headers["X-Migration-Route"]))
        # The app gets the address as it was sent.
        self.assertTrue(text.startswith("new GET /%68ello"))

    def test_doubled_slashes_do_not_walk_around_a_switch_either(self) -> None:
        for address in ("//hello", "/hello", "/12//update", "///12///update"):
            self.assertEqual("new", self.ask("GET", address)[1]["X-Migration-App"], address)
        self.assertEqual("old", self.ask("GET", "//")[1]["X-Migration-App"])
        self.assertEqual((404, "proxy"), (lambda answer: (answer[0], answer[1]["X-Migration-App"]))(self.ask("GET", "//_bruinet")))

    def test_a_body_sent_in_chunks_arrives_whole_and_the_next_request_is_read_right(self) -> None:
        connection = http.client.HTTPConnection("127.0.0.1", self.proxy.server_address[1], timeout=10)
        try:
            connection.request("POST", "/hello", body=iter([b"title=", b"in chunks"]), headers={"Transfer-Encoding": "chunked"}, encode_chunked=True)
            first = connection.getresponse().read().decode()
            connection.request("GET", "/")
            second = connection.getresponse().read().decode()
        finally:
            connection.close()
        self.assertIn("body=title=in chunks", first)
        self.assertNotIn("the app got chunks", first)
        self.assertTrue(second.startswith("old GET /"))

    def test_a_length_that_is_no_number_is_a_400(self) -> None:
        status, headers, _ = self.ask("POST", "/hello", headers={"Content-Length": "abc"})
        self.assertEqual((400, "proxy"), (status, headers["X-Migration-App"]))

    def test_a_header_that_is_there_twice_arrives_twice(self) -> None:
        connection = http.client.HTTPConnection("127.0.0.1", self.proxy.server_address[1], timeout=10)
        try:
            connection.putrequest("GET", "/")
            connection.putheader("X-Twice", "one")
            connection.putheader("X-Twice", "two")
            connection.endheaders()
            text = connection.getresponse().read().decode()
        finally:
            connection.close()
        self.assertIn("accepts=['one', 'two']", text)

    def test_an_answer_without_a_body_gets_no_length(self) -> None:
        status, headers, text = self.ask("GET", "/unchanged")
        self.assertEqual((304, "", '"v1"'), (status, text, headers["ETag"]))
        self.assertNotIn("Content-Length", headers)

    def test_a_table_that_is_gone_for_a_moment_keeps_the_last_good_one(self) -> None:
        self.routes.unlink()
        self.assertTrue(self.ask("GET", "/hello")[2].startswith("new "))

    def test_an_address_no_other_row_matches_goes_to_the_app_of_the_row_with_a_star(self) -> None:
        self.switch(TABLE + STAR)
        status, headers, text = self.ask("GET", "/missing")
        self.assertEqual((404, "new", "*"), (status, headers["X-Migration-App"], headers["X-Migration-Route"]))
        self.assertTrue(text.startswith("new "))
        self.assertTrue(self.ask("GET", "/twelve/update")[2].startswith("new "))
        # A row of its own still decides for its address.
        self.assertEqual(("old", "/"), self.said("/"))
        self.assertTrue(self.ask("GET", "/static/css/site.css")[2].startswith("old "))

    def test_the_row_with_a_star_is_asked_last_wherever_it_is_written(self) -> None:
        self.switch(TABLE.replace("| `/` | old | index |", STAR + "| `/` | old | index |"))
        self.assertEqual(("old", "/"), self.said("/"))
        self.assertEqual(("new", "/hello"), self.said("/hello"))
        self.assertEqual(("new", "*"), self.said("/missing"))

    def test_the_row_with_a_star_is_switched_and_switched_back_as_any_row(self) -> None:
        self.switch(TABLE + STAR.replace("new", "old"))
        self.assertEqual(("old", "*"), self.said("/missing"))
        self.switch(TABLE + STAR)
        self.assertEqual(("new", "*"), self.said("/missing"))
        self.switch(TABLE)
        self.assertEqual(("old", "-"), self.said("/missing"))

    def test_the_row_with_a_star_does_not_open_the_test_bridge(self) -> None:
        self.switch(TABLE + STAR)
        for path in ("/_bruinet", "/%5Fbruinet/state/reset", "//_bruinet"):
            status, headers, _ = self.ask("POST", path, body="{}")
            self.assertEqual((404, "proxy"), (status, headers["X-Migration-App"]), path)

    def test_an_app_that_is_down_is_a_502(self) -> None:
        self.new.shutdown()
        self.new.server_close()
        status, headers, text = self.ask("GET", "/hello")
        self.assertEqual((502, "new"), (status, headers["X-Migration-App"]))
        self.assertIn("did not answer", text)

    def test_the_test_bridge_is_not_reachable_in_another_case_either(self) -> None:
        for path in ("/_BRUINET", "/_Bruinet/state/reset", "/%5FBRUINET/requests"):
            status, headers, _ = self.ask("POST", path, body="{}")
            self.assertEqual((404, "proxy"), (status, headers["X-Migration-App"]), path)

    def test_the_case_counts_unless_the_pack_says_it_does_not(self) -> None:
        self.assertEqual(("old", "-"), self.said("/HELLO"))
        apps = {name: f"http://127.0.0.1:{server.server_address[1]}" for name, server in (("old", self.old), ("new", self.new))}
        caseless = proxy.make_server(0, apps, self.routes, pattern=without_case)
        threading.Thread(target=caseless.serve_forever, daemon=True).start()
        try:
            for path in ("/HELLO", "/%48ello", "/12/UPDATE", "//Hello"):
                connection = http.client.HTTPConnection("127.0.0.1", caseless.server_address[1], timeout=10)
                connection.request("GET", path)
                answer = connection.getresponse()
                answer.read()
                self.assertEqual("new", answer.getheader("X-Migration-App"), path)
                connection.close()
        finally:
            caseless.shutdown()
            caseless.server_close()

    def said(self, path: str) -> tuple[str, str]:
        """The app that answered a path, and the row that sent it there."""
        headers = self.ask("GET", path)[1]
        return headers["X-Migration-App"], headers["X-Migration-Route"]

    def switch(self, table: str) -> None:
        self.routes.write_text(table, encoding="utf-8")
        # A file written twice within the clock's grain would look unchanged.
        stamp = self.routes.stat().st_mtime_ns + 1_000_000_000
        os.utime(self.routes, ns=(stamp, stamp))


class RouteTableTests(unittest.TestCase):
    def test_the_rows_are_read_in_order(self) -> None:
        routes = proxy.read_routes(TABLE, {"old", "new"}, form)
        self.assertEqual([("/", "old"), ("/hello", "new"), ("/<n>/update", "new"), ("/static/<rest>", "old")],
                         [(address, app) for address, _, app in routes])

    def test_what_is_wrong_is_named_with_its_line(self) -> None:
        for change, message in (
            (("| `/hello` | new |", "| `/hello` | both |"), "line 8: the app 'both'"),
            (("| `/hello` | new |", "| `hello` | new |"), "line 8: the address 'hello'"),
            (("| `/hello` | new |", "| `/` | new |"), "line 8: the address '/' is in the table twice"),
        ):
            with self.assertRaises(proxy.RouteTableError) as raised:
                proxy.read_routes(TABLE.replace(*change), {"old", "new"}, form)
            self.assertIn(message, str(raised.exception))

    def test_a_file_without_a_table_is_refused(self) -> None:
        with self.assertRaises(proxy.RouteTableError):
            proxy.read_routes("# Routes\n\nNothing here.\n", {"old", "new"})

    def test_the_row_with_a_star_is_read_and_comes_last(self) -> None:
        routes = proxy.read_routes(TABLE.replace("| `/hello` | new | hello |\n", STAR + "| `/hello` | new | hello |\n"), {"old", "new"})
        self.assertEqual([("/", "old"), ("/hello", "new"), ("/<n>/update", "new"), ("/static/<rest>", "old"), ("*", "new")],
                         [(address, app) for address, _, app in routes])
        # Alone it is a table too: every address to one app.
        only = proxy.read_routes("| Address | App |\n|---|---|\n| * | new |\n", {"old", "new"})
        self.assertEqual([("*", "new")], [(address, app) for address, _, app in only])

    def test_two_rows_with_a_star_are_refused(self) -> None:
        with self.assertRaises(proxy.RouteTableError) as raised:
            proxy.read_routes(TABLE + STAR + STAR.replace("new", "old"), {"old", "new"}, form)
        self.assertIn("line 12: the address '*' is in the table twice", str(raised.exception))

    def test_only_a_star_alone_is_that_row(self) -> None:
        for address in ("**", "*/"):
            with self.assertRaises(proxy.RouteTableError, msg=address) as raised:
                proxy.read_routes(TABLE + f"| `{address}` | new | x |\n", {"old", "new"})
            self.assertIn("line 11", str(raised.exception))


class FormTests(unittest.TestCase):
    def test_without_a_pack_an_address_is_matched_as_it_is_written(self) -> None:
        routes = proxy.read_routes(TABLE, {"old", "new"})
        matches = {address: pattern for address, pattern, _ in routes}
        self.assertTrue(matches["/<n>/update"].match("/<n>/update"))
        self.assertFalse(matches["/<n>/update"].match("/12/update"))
        self.assertFalse(matches["/hello"].match("/Hello"))

    def test_a_packs_patterns_file_is_loaded(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            file = Path(folder) / "patterns.py"
            file.write_text("import re\n\ndef pattern(address):\n    return re.compile('x' + re.escape(address))\n", encoding="utf-8")
            self.assertEqual("x/a", proxy.load_patterns(file)("/a").pattern)


class LineTests(unittest.TestCase):
    def test_the_line_it_prints_names_the_app_it_was_given(self) -> None:
        self.assertEqual(" * Flaskr (proxy) on http://127.0.0.1:5002", proxy.line(5002, "Flaskr"))
        self.assertEqual(" * proxy on http://127.0.0.1:5002", proxy.line(5002))
        self.assertEqual(" * eShop (proxy) on http://localhost:5002", proxy.line(5002, "eShop", "localhost"))

    def test_nothing_in_the_proxy_names_an_example_or_a_packs_form(self) -> None:
        text = Path(proxy.__file__).read_text(encoding="utf-8").lower()
        for word in ("flaskr", "eshop", "flask", "<int:", "{id"):
            self.assertNotIn(word, text)
        self.assertFalse(hasattr(proxy, "ROUTES"))


if __name__ == "__main__":
    unittest.main()
