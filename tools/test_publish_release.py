#!/usr/bin/env python3
"""Checks publish_release.py against a GitHub in memory. It publishes nothing."""
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
from unittest import mock

import publish_release
from publish_release import AUTHOR, NOT_PLAYABLE, PACKAGES, plan, publish

REPOSITORY = "someone/game"


class GitHub:
    """Its tags and releases, and the call that must fail, if any."""

    def __init__(self):
        self.tags, self.releases, self.fail, self.calls = {}, [], None, []
        self.unavailable, self.garbled, self.hide_tags = 0, False, False

    def draft(self, tag, author=AUTHOR, assets=(), **fields):
        self.releases.append({"id": len(self.calls) + 100, "tag_name": tag, "draft": True, "prerelease": False,
                              "author": {"login": author}, "assets": list(assets), **fields})

    def __call__(self, *args, data=None):
        self.calls.append(args)
        if self.garbled and args[1].startswith(f"repos/{REPOSITORY}/releases/"):
            self.garbled = False
            return ""
        if self.unavailable:
            self.unavailable -= 1
            raise RuntimeError("HTTP 503")
        if "matching-refs" in args[-1]:
            # GitHub answers with every tag that starts like this one.
            start = "refs/tags/" + args[-1].rsplit("/", 1)[1]
            if self.hide_tags:
                return "[]"
            return json.dumps([{"ref": ref, "object": {"sha": sha}} for ref, sha in self.tags.items() if ref.startswith(start)])
        if "--paginate" in args:
            return json.dumps([self.releases[:1], self.releases[1:]])
        method, path = args[2:4] if args[1] == "-X" else ("GET", args[1])
        if method == "POST" and path == f"repos/{REPOSITORY}/releases":
            self.draft(data["tag_name"], target=data["target_commitish"], prerelease=data["prerelease"], body=data["body"])
            return json.dumps(self.releases[-1])
        release = next(release for release in self.releases if f"/{release['id']}" in path)
        if method == "GET":
            return json.dumps(release)
        if method == "DELETE":
            self.releases.remove(release)
        elif method == "POST":
            if self.fail == "upload" and release["assets"]:
                raise RuntimeError("the connection was lost")
            content = b"other" if self.fail == "corrupt" else Path(args[-1]).read_bytes()
            release["assets"].append({"name": path.rsplit("=", 1)[1], "state": "uploaded",
                                      "digest": "sha256:" + hashlib.sha256(content).hexdigest()})
        elif self.fail == "publish":
            raise RuntimeError("the connection was lost")
        else:
            release.update(data)
            self.tags.setdefault("refs/tags/" + release["tag_name"], release["target"])
            self.garbled, self.hide_tags = self.fail == "garbled", self.fail == "hidden"
            self.unavailable = {"slow": 3, "down": 1000}.get(self.fail, 0)
            if self.fail in ("answer", "slow", "down"):
                raise RuntimeError("the connection was lost")
        return ""


class PublishTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        for name in ("game", "docs/releases", "licenses", "packages"):
            (self.root / name).mkdir(parents=True)
        self.set_version("0.4.0")
        self.summary = self.root / "docs/releases/v0.4.0.md"
        self.summary.write_text("Ya está el capítulo.\n", encoding="utf-8")
        (self.root / "licenses/dotnet-windows.txt").write_text("The notice.\n", encoding="utf-8")
        for name in PACKAGES:
            (self.root / "packages" / name).write_bytes(name.encode())
        self.github = GitHub()
        for patch in (mock.patch("time.sleep"), mock.patch.object(publish_release, "gh", self.github), mock.patch("builtins.print"),
                      mock.patch.dict("os.environ", {"GITHUB_STEP_SUMMARY": ""})):
            patch.start()
            self.addCleanup(patch.stop)

    def set_version(self, version):
        (self.root / "game/project.godot").write_text(f'config/name="x"\nconfig/version="{version}"\n')

    def publish(self, commit="abc"):
        publish(self.root, REPOSITORY, commit, self.root / "packages")

    def test_new_version(self):
        self.assertTrue(plan(self.root, REPOSITORY))
        self.publish()
        release, = self.github.releases
        self.assertEqual((release["draft"], release["prerelease"], len(release["assets"])), (False, False, 2))
        self.assertEqual(self.github.tags, {"refs/tags/v0.4.0": "abc"})
        self.assertTrue(release["body"].startswith("Ya está el capítulo.\n"))
        self.assertIn("```text\nThe notice.\n```", release["body"])

    def test_version_with_tag_changes_nothing(self):
        self.github.tags["refs/tags/v0.4.0"] = "old"
        self.summary.unlink()
        self.assertFalse(plan(self.root, REPOSITORY))
        self.publish()
        self.assertEqual((self.github.tags, self.github.releases), ({"refs/tags/v0.4.0": "old"}, []))

    def test_longer_tag_is_another_version(self):
        self.github.tags["refs/tags/v0.4.01"] = "old"
        self.assertTrue(plan(self.root, REPOSITORY))

    def test_two_integrations_of_the_same_version(self):
        self.publish("first")
        self.publish("second")
        self.assertEqual(self.github.tags, {"refs/tags/v0.4.0": "first"})
        self.assertEqual(len(self.github.releases), 1)

    def test_failures_leave_no_tag_and_can_be_retried(self):
        for failure in ("upload", "corrupt", "publish"):
            with self.subTest(failure=failure):
                self.github.__init__()
                self.github.fail = failure
                with self.assertRaises((RuntimeError, ValueError)):
                    self.publish()
                self.assertEqual(self.github.tags, {})
                self.assertTrue(all(release["draft"] for release in self.github.releases))
                self.github.fail = None
                self.publish()
                self.assertEqual(self.github.tags, {"refs/tags/v0.4.0": "abc"})
                self.assertEqual([release["draft"] for release in self.github.releases], [False])

    def test_published_without_an_answer(self):
        for failure in ("answer", "slow", "garbled"):
            with self.subTest(failure=failure):
                self.github.__init__()
                self.github.fail = failure
                self.publish()
                self.assertEqual(self.github.tags, {"refs/tags/v0.4.0": "abc"})
                self.assertFalse(self.github.releases[0]["draft"])

    def test_published_but_never_confirmed(self):
        self.github.fail = "down"
        with self.assertRaisesRegex(ValueError, "did not confirm"):
            self.publish()
        self.github.unavailable = 0
        self.publish("other")
        self.assertEqual(self.github.tags, {"refs/tags/v0.4.0": "abc"})
        self.assertEqual(len(self.github.releases), 1)

    def test_published_with_a_tag_that_does_not_appear(self):
        self.github.fail = "hidden"
        with self.assertRaisesRegex(ValueError, "did not confirm.*the tag does not appear"):
            self.publish()

    def test_drafts_of_people_are_kept(self):
        self.github.draft("v0.4.0", author="someone")
        self.github.draft("v0.5.0")
        self.publish()
        self.assertEqual([release["draft"] for release in self.github.releases], [True, True, False])

    def test_tag_created_meanwhile(self):
        create = self.github.draft

        def create_and_tag(*args, **fields):
            create(*args, **fields)
            self.github.tags["refs/tags/v0.4.0"] = "other"

        self.github.draft = create_and_tag
        with self.assertRaisesRegex(ValueError, "meanwhile"):
            self.publish()
        self.assertTrue(self.github.releases[0]["draft"])

    def test_only_what_cannot_be_played_is_a_prerelease(self):
        self.summary.write_text(f"{NOT_PLAYABLE}\nSolo se ve el mapa.\n", encoding="utf-8")
        self.publish()
        self.assertTrue(self.github.releases[0]["prerelease"])
        self.assertTrue(self.github.releases[0]["body"].startswith("Solo se ve el mapa.\n"))

    def test_mention_of_the_mark_is_text(self):
        text = f"Ya se puede jugar. Quitamos la marca `{NOT_PLAYABLE}`."
        self.summary.write_text(text, encoding="utf-8")
        self.publish()
        self.assertFalse(self.github.releases[0]["prerelease"])
        self.assertTrue(self.github.releases[0]["body"].startswith(text))

    def test_summary_is_required(self):
        self.summary.write_text(NOT_PLAYABLE, encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "is empty"):
            plan(self.root, REPOSITORY)
        self.summary.unlink()
        for step in (lambda: plan(self.root, REPOSITORY), self.publish):
            with self.assertRaisesRegex(ValueError, "Missing docs/releases/v0.4.0.md"):
                step()
        self.assertEqual(self.github.releases, [])

    def test_version_must_be_three_numbers(self):
        for version in ("0.4", "0.4.0-beta", "v0.4.0", ""):
            self.set_version(version)
            with self.subTest(version=version), self.assertRaisesRegex(ValueError, "config/version"):
                plan(self.root, REPOSITORY)


if __name__ == "__main__":
    unittest.main()
