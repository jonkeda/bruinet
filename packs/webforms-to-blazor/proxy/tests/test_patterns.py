"""The Web Forms form of a route table's addresses, alone and in the generic proxy. Standard
library only:

    python -m unittest discover -s packs/webforms-to-blazor/proxy/tests

from Bruinet's root.
"""

from __future__ import annotations

import http.client
import sys
import tempfile
import threading
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

PACKS = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(PACKS / "webforms-to-blazor" / "proxy"))
sys.path.insert(0, str(PACKS / "_shared" / "proxy"))

import patterns  # noqa: E402
import proxy  # noqa: E402


class WebFormsPatternTests(unittest.TestCase):
    def test_a_part_of_the_route_is_one_part_of_the_path(self) -> None:
        rule = patterns.pattern("/Catalog/Details/{id}")
        self.assertTrue(rule.match("/Catalog/Details/7"))
        self.assertTrue(rule.match("/Catalog/Details/abc"))
        self.assertFalse(rule.match("/Catalog/Details/7/more"))
        self.assertFalse(rule.match("/Catalog/Details/"))

    def test_a_number_and_the_rest(self) -> None:
        self.assertTrue(patterns.pattern("/Item/{id:int}").match("/Item/12"))
        self.assertFalse(patterns.pattern("/Item/{id:int}").match("/Item/twelve"))
        self.assertTrue(patterns.pattern("/Content/{*file}").match("/Content/css/site.css"))
        self.assertTrue(patterns.pattern("/Content/{**file}").match("/Content/site.css"))

    def test_two_parts_in_one_route(self) -> None:
        self.assertTrue(patterns.pattern("/Default/index/{index}/size/{size}").match("/default/INDEX/1/Size/10"))

    def test_the_case_does_not_count(self) -> None:
        self.assertTrue(patterns.pattern("/About.aspx").match("/about.ASPX"))
        self.assertTrue(patterns.pattern("/Catalog/Details/{id}").match("/catalog/DETAILS/1"))

    def test_the_rest_of_an_address_is_written_as_it_is(self) -> None:
        self.assertFalse(patterns.pattern("/About.aspx").match("/AboutXaspx"))
        self.assertFalse(patterns.pattern("/About.aspx").match("/About"))


def app(name: str) -> ThreadingHTTPServer:
    """An app that says who it is."""

    class Handler(BaseHTTPRequestHandler):
        protocol_version = "HTTP/1.1"

        def do_GET(self) -> None:
            content = f"{name} {self.path}".encode()
            self.send_response(200)
            self.send_header("Content-Length", str(len(content)))
            self.end_headers()
            self.wfile.write(content)

        def log_message(self, *_) -> None:
            pass

    server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    server.daemon_threads = True
    threading.Thread(target=server.serve_forever, daemon=True).start()
    return server


class SwitchTests(unittest.TestCase):
    def test_a_switch_is_not_walked_around_by_the_case_or_an_escape(self) -> None:
        old, new = app("old"), app("new")
        with tempfile.TemporaryDirectory() as folder:
            routes = Path(folder) / "routes.md"
            routes.write_text("| Address | App |\n|---|---|\n| `/Catalog/Details/{id}` | new |\n| `/About.aspx` | old |\n", encoding="utf-8")
            apps = {"old": f"http://127.0.0.1:{old.server_address[1]}", "new": f"http://127.0.0.1:{new.server_address[1]}"}
            server = proxy.make_server(0, apps, routes, pattern=patterns.pattern)
            threading.Thread(target=server.serve_forever, daemon=True).start()
            try:
                for path, which in (("/Catalog/Details/1", "new"), ("/catalog/details/1", "new"), ("/%63atalog/Details/1", "new"),
                                    ("/CATALOG//DETAILS/1", "new"), ("/About.aspx", "old"), ("/Catalog/Details.aspx", "old")):
                    connection = http.client.HTTPConnection("127.0.0.1", server.server_address[1], timeout=10)
                    connection.request("GET", path)
                    answer = connection.getresponse()
                    answer.read()
                    connection.close()
                    self.assertEqual(which, answer.getheader("X-Migration-App"), path)
            finally:
                for running in (server, old, new):
                    running.shutdown()
                    running.server_close()


if __name__ == "__main__":
    unittest.main()
