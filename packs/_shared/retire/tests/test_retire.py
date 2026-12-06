"""The shared part of removal on a copy, on a small git repository made for the test. Standard
library and git only:

    python -m unittest discover -s packs/_shared/retire/tests

from Bruinet's root.
"""

from __future__ import annotations

import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import retire  # noqa: E402


def git(cwd: Path, *arguments: str) -> None:
    subprocess.run(["git", *arguments], cwd=cwd, check=True, capture_output=True)


class RetireTests(unittest.TestCase):
    def setUp(self) -> None:
        self._folder = tempfile.TemporaryDirectory()
        self.place = Path(self._folder.name)
        self.repository = self.place / "repo"
        example = self.repository / "examples" / "shop"
        (example / "source").mkdir(parents=True)
        (example / "target").mkdir()
        (example / "source" / "old.py").write_text("print('old')\n", encoding="utf-8")
        (example / "target" / "app.cfg").write_bytes(b"schema = ../source/schema.sql\r\nport = 1\r\n")
        (example / "units.md").write_text("| Old code | kept by D-1 |\n| Target | `target` |\n", encoding="utf-8")
        (self.repository / "AGENTS.md").write_text("rules\n", encoding="utf-8")
        (self.repository / "other.txt").write_text("not copied\n", encoding="utf-8")
        git(self.repository, "init", "-q")
        git(self.repository, "-c", "user.email=t@t", "-c", "user.name=t", "add", "-A")
        git(self.repository, "-c", "user.email=t@t", "-c", "user.name=t", "commit", "-q", "-m", "one")
        (example / "uncommitted.txt").write_text("only in the working tree\n", encoding="utf-8")

    def tearDown(self) -> None:
        self._folder.cleanup()

    def copy(self) -> retire.Copy:
        return retire.Copy.make(self.place / "copy", self.repository, ["examples/shop", "AGENTS.md"])

    def test_the_copy_is_the_last_commit_of_the_paths_asked_for(self) -> None:
        copy = self.copy()
        self.assertEqual(40, len(copy.commit))
        self.assertTrue((copy.out / "examples/shop/source/old.py").is_file())
        self.assertTrue((copy.out / "AGENTS.md").is_file())
        self.assertFalse((copy.out / "other.txt").exists())
        self.assertFalse((copy.out / "examples/shop/uncommitted.txt").exists())
        self.assertFalse((copy.out / ".git").exists())

    def test_a_copy_is_made_only_in_a_new_folder_outside_the_repository(self) -> None:
        with self.assertRaisesRegex(ValueError, "inside the repository"):
            retire.Copy.make(self.repository / "copy", self.repository, ["AGENTS.md"])
        (self.place / "there").mkdir()
        with self.assertRaisesRegex(ValueError, "there already"):
            retire.Copy.make(self.place / "there", self.repository, ["AGENTS.md"])

    def test_an_edit_must_find_its_text_once_and_keeps_the_line_ends(self) -> None:
        tree = self.copy().tree
        tree.replace("examples/shop/target/app.cfg", "../source/schema.sql", "schema.sql")
        self.assertEqual(b"schema = schema.sql\r\nport = 1\r\n", (tree.root / "examples/shop/target/app.cfg").read_bytes())
        with self.assertRaisesRegex(retire.Stale, "expected once, found 0 times"):
            tree.replace("examples/shop/target/app.cfg", "../source/schema.sql", "x")
        with self.assertRaisesRegex(retire.Stale, "is not there"):
            tree.replace("examples/shop/nothing.md", "a", "b")

    def test_the_old_app_is_removed_and_what_the_new_app_reads_is_moved(self) -> None:
        tree = self.copy().tree
        tree.move("examples/shop/source/old.py", "examples/shop/target/kept.py")
        tree.delete("examples/shop/source")
        tree.replace("examples/shop/units.md", "| Old code | kept by D-1 |\n", "")
        self.assertFalse((tree.root / "examples/shop/source").exists())
        self.assertTrue((tree.root / "examples/shop/target/kept.py").is_file())
        self.assertNotIn("Old code", (tree.root / "examples/shop/units.md").read_text(encoding="utf-8"))
        self.assertEqual(3, len(tree.done))
        with self.assertRaisesRegex(retire.Stale, "is not there"):
            tree.delete("examples/shop/source")

    def test_a_linked_folder_is_there_while_the_checks_run_and_what_it_points_to_stays(self) -> None:
        copy = self.copy()
        with copy.linked("bruinet", self.repository / "examples") as link:
            self.assertTrue((link / "shop" / "units.md").is_file())
        self.assertFalse((copy.out / "bruinet").exists())
        self.assertTrue((self.repository / "examples" / "shop" / "units.md").is_file())

    def test_the_report_holds_only_when_every_check_holds_and_says_each(self) -> None:
        copy = self.copy()
        report = retire.Report()
        self.assertFalse(report.holds)
        python = sys.executable
        self.assertTrue(report.run("passes", [python, "-c", "print('3 passed'); print('done')"], copy.out, says="passed"))
        self.assertFalse(report.run("fails", [python, "-c", "import sys; print('1 failed'); sys.exit(1)"], copy.out))
        written = report.write(copy, "run.py retire", "The old app was removed here.").read_text(encoding="utf-8")
        self.assertIn(copy.commit, written)
        self.assertIn("| passes | holds | 3 passed |", written)
        self.assertIn("| fails | FAILS | 1 failed |", written)
        self.assertIn("Not every check holds", written)
        self.assertFalse(report.holds)

    def test_a_discarded_copy_is_gone(self) -> None:
        copy = self.copy()
        copy.discard()
        self.assertFalse(copy.out.exists())


if __name__ == "__main__":
    unittest.main()
