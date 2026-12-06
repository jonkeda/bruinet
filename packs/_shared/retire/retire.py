"""Removal of the old app, proven on a copy: what every example's `run.py retire` has in common.

An example keeps its old app, as oracle and benchmark. That the new app stands alone is shown on a
throwaway copy: made from the last commit, outside the repository, with the old app removed by
exact edits, and checked there. This module is the part no pair owns (D-020 of eShop):

- `Copy.make(out, repository, paths)`: the copy of the paths as the last commit has them, without
  git history, in a folder that does not exist yet and is not inside the repository;
- `Tree`: the edits, each of which must find its text exactly once, or the run stops (`Stale`): a
  removal that is silently out of date would prove nothing;
- `Copy.linked(...)`: Bruinet linked into the copy for the checks, and unlinked before anything is
  removed;
- `Report`: each check a named command with what counts as passing, and `RETIRED.md` with each.

The example gives what is removed and what is checked. Standard library only.
"""

from __future__ import annotations

import contextlib
import io
import os
import shutil
import socket
import subprocess
import tarfile
import time
from collections.abc import Iterator
from dataclasses import dataclass, field
from pathlib import Path


class Stale(Exception):
    """The copy is not what the removal was written for."""


class Tree:
    """The copy, with the edits that remove the old app. Text is edited with `\\n` and written back
    with the line ends it had."""

    def __init__(self, root: Path) -> None:
        self.root = root
        self.done: list[str] = []

    def _read(self, path: str) -> tuple[str, bool]:
        target = self.root / path
        if not target.is_file():
            raise Stale(f"{path}: is not there")
        raw = target.read_bytes().decode("utf-8")
        return raw.replace("\r\n", "\n"), "\r\n" in raw

    def _write(self, path: str, text: str, crlf: bool) -> None:
        (self.root / path).write_bytes((text.replace("\n", "\r\n") if crlf else text).encode("utf-8"))

    def replace(self, path: str, old: str, new: str) -> None:
        """Replaces a text that the file has exactly once."""
        text, crlf = self._read(path)
        if text.count(old) != 1:
            raise Stale(f"{path}: expected once, found {text.count(old)} times: {old!r}")
        self._write(path, text.replace(old, new), crlf)
        self.done.append(f"changed `{path}`")

    def write(self, path: str, text: str) -> None:
        target = self.root / path
        crlf = target.exists() and b"\r\n" in target.read_bytes()
        target.parent.mkdir(parents=True, exist_ok=True)
        self._write(path, text, crlf)
        self.done.append(f"wrote `{path}`")

    def move(self, source: str, target: str) -> None:
        """Moves what the new app still reads of the old app into the new app."""
        if not (self.root / source).exists():
            raise Stale(f"{source}: is not there")
        if (self.root / target).exists():
            raise Stale(f"{target}: is there already")
        (self.root / target).parent.mkdir(parents=True, exist_ok=True)
        (self.root / source).rename(self.root / target)
        self.done.append(f"moved `{source}` to `{target}`")

    def delete(self, path: str) -> None:
        target = self.root / path
        if not target.exists():
            raise Stale(f"{path}: is not there")
        shutil.rmtree(target) if target.is_dir() else target.unlink()
        self.done.append(f"removed `{path}`")


def link_folder(link: Path, to: Path) -> None:
    """Makes `link` a link to the folder `to`: a junction on Windows, which needs no rights."""
    if os.name == "nt":
        subprocess.run(["cmd", "/c", "mklink", "/J", str(link), str(to)], check=True, capture_output=True)
    else:
        link.symlink_to(to, target_is_directory=True)


def unlink_folder(link: Path) -> None:
    """Takes the link away and leaves what it points to. Never removed as a folder with what is in it:
    that would remove what it points to."""
    if os.name == "nt":
        subprocess.run(["cmd", "/c", "rmdir", str(link)], check=True, capture_output=True)
    else:
        link.unlink()


@dataclass
class Copy:
    """A copy of some paths of a repository, as its last commit has them."""

    out: Path
    commit: str
    tree: Tree

    @staticmethod
    def make(out: Path, repository: Path, paths: list[str]) -> Copy:
        out = out.resolve()
        repository = repository.resolve()
        if out.exists():
            raise ValueError(f"{out} is there already. The copy is made in a folder that does not exist yet.")
        if repository == out or repository in out.parents:
            raise ValueError(f"{out} is inside the repository. The copy is made outside it.")
        commit = subprocess.run(["git", "rev-parse", "HEAD"], cwd=repository, check=True, capture_output=True, text=True).stdout.strip()
        archive = subprocess.run(["git", "archive", "--format=tar", commit, *paths], cwd=repository, check=True, capture_output=True).stdout
        out.mkdir(parents=True)
        with tarfile.open(fileobj=io.BytesIO(archive)) as tar:
            tar.extractall(out, filter="data")
        return Copy(out, commit, Tree(out))

    @contextlib.contextmanager
    def linked(self, name: str, to: Path) -> Iterator[Path]:
        """A folder of the repository (Bruinet) linked into the copy while the checks run."""
        link = self.out / name
        link_folder(link, to)
        try:
            yield link
        finally:
            unlink_folder(link)

    def discard(self) -> None:
        shutil.rmtree(self.out)


@dataclass
class Report:
    """The checks of a copy: each a named command and the line that says what it found."""

    results: list[tuple[str, bool, str]] = field(default_factory=list)

    def add(self, what: str, holds: bool, said: str) -> bool:
        self.results.append((what, holds, said[:200]))
        print(("ok     " if holds else "FAILED ") + f"{what}: {said[:200]}", flush=True)
        return holds

    def run(self, what: str, command: list[str], cwd: Path, environment: dict[str, str] | None = None, says: str = "") -> bool:
        """Runs a check; it holds when the command exits 0. Keeps the last line that has `says`, or
        the last line."""
        print(f"--- {what}", flush=True)
        done = subprocess.run(command, cwd=cwd, env=environment, capture_output=True, text=True, encoding="utf-8", errors="replace")
        lines = [line.strip() for line in (done.stdout + "\n" + done.stderr).splitlines() if line.strip()]
        said = next((line for line in reversed(lines) if says and says in line), lines[-1] if lines else "")
        return self.add(what, done.returncode == 0, said)

    @property
    def holds(self) -> bool:
        return bool(self.results) and all(holds for _, holds, _ in self.results)

    def write(self, copy: Copy, made_by: str, removed: str) -> Path:
        """`RETIRED.md` in the copy: the commit, what was removed, each check and what the edits did."""
        lines = [
            "# Removal proven on a copy\n",
            f"Made by `{made_by}` from commit `{copy.commit}` on {time.strftime('%Y-%m-%d')}.\n",
            removed.strip() + "\n",
            "| Check | Result | Says |\n|---|---|---|",
        ]
        lines += [f"| {what} | {'holds' if holds else 'FAILS'} | {said.replace('|', '/')} |" for what, holds, said in self.results]
        lines.append("\n" + ("Every check holds: the new app stands alone." if self.holds else "Not every check holds: the new app does not stand alone yet.") + "\n")
        lines.append("What the edits did:\n\n" + "\n".join(f"- {line}" for line in copy.tree.done) + "\n")
        report = copy.out / "RETIRED.md"
        report.write_text("\n".join(lines), encoding="utf-8", newline="\n")
        return report


def free_port() -> int:
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        return listener.getsockname()[1]


def wait_for(port: int, process: subprocess.Popen, seconds: int = 600) -> None:
    """Waits until something listens on the port; fails when the process ended first."""
    for _ in range(seconds * 4):
        if process.poll() is not None:
            raise RuntimeError(f"The app ended before it listened on port {port}.")
        with socket.socket() as probe:
            probe.settimeout(0.25)
            if probe.connect_ex(("127.0.0.1", port)) == 0:
                return
        time.sleep(0.25)
    raise RuntimeError(f"Nothing listened on port {port} in {seconds} seconds.")


def stop(process: subprocess.Popen) -> None:
    """Stops an app started by a script, with the processes it started itself."""
    if process.poll() is None:
        if os.name == "nt":
            subprocess.run(["taskkill", "/PID", str(process.pid), "/T", "/F"], capture_output=True)
        else:
            process.terminate()
    process.wait(timeout=20)
