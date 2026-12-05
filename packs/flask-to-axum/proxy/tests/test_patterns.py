"""The Flask form of a route table's addresses. Standard library only:

    python -m unittest discover -s packs/flask-to-axum/proxy/tests

from Bruinet's root.
"""

from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import patterns  # noqa: E402


class FlaskPatternTests(unittest.TestCase):
    def test_a_number_is_digits(self) -> None:
        rule = patterns.pattern("/<int:id>/update")
        self.assertTrue(rule.match("/12/update"))
        self.assertFalse(rule.match("/twelve/update"))

    def test_a_path_is_the_rest_and_a_name_one_part(self) -> None:
        self.assertTrue(patterns.pattern("/static/<path:filename>").match("/static/css/site.css"))
        self.assertTrue(patterns.pattern("/user/<name>").match("/user/ann"))
        self.assertFalse(patterns.pattern("/user/<name>").match("/user/ann/posts"))

    def test_the_rest_of_an_address_is_written_as_it_is(self) -> None:
        self.assertFalse(patterns.pattern("/a.b").match("/axb"))
        self.assertFalse(patterns.pattern("/hello").match("/hello/more"))

    def test_the_case_counts_as_it_does_for_flask(self) -> None:
        self.assertFalse(patterns.pattern("/hello").match("/Hello"))
        self.assertFalse(patterns.pattern("/<int:id>/update").match("/12/UPDATE"))


if __name__ == "__main__":
    unittest.main()
