#!/usr/bin/env python3
"""Publishes the version in game/project.godot from GitHub Actions. .github/workflows/release.yml runs it.

    python3 tools/publish_release.py plan
    python3 tools/publish_release.py publish <folder with both packages>

"plan" says whether that version still has to be published, and checks its summary. "publish" creates the
release as a draft, which has no tag, and publishes it only once it is complete. GitHub creates the tag in
that last step, so a failure before it leaves nothing that prevents another attempt.
"""
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
PACKAGES = ("FE4-linux-x86_64.zip", "FE4-windows-x86_64.zip")
NOT_PLAYABLE = "<!-- pre-release -->"
# Only its own drafts are deleted, never one that a person is writing.
AUTHOR = "github-actions[bot]"


def gh(*args):
    result = subprocess.run(["gh", *args], stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
    if result.returncode:
        raise RuntimeError(f"gh {' '.join(args[:3])} failed: {result.stderr.strip()}")
    return result.stdout


def read_version(project):
    found = re.findall(r'^config/version="(\d+\.\d+\.\d+)"$', project, re.MULTILINE)
    if len(found) != 1:
        raise ValueError('game/project.godot needs one config/version="X.Y.Z", with only numbers.')
    return found[0]


def read_summary(root, tag):
    """The summary of the version, and whether it is a pre-release."""
    path = root / f"docs/releases/{tag}.md"
    if not path.is_file():
        raise ValueError(f"Missing docs/releases/{tag}.md. Write there, in Spanish, what this version brings.")
    text = path.read_text(encoding="utf-8")
    summary = text.replace(NOT_PLAYABLE, "").strip()
    if not summary:
        raise ValueError(f"docs/releases/{tag}.md is empty. Write there, in Spanish, what this version brings.")
    return summary, NOT_PLAYABLE in text


def notes(root, summary):
    dotnet = (root / "licenses/dotnet-windows.txt").read_text(encoding="utf-8").strip()
    return f"{summary}\n\n## Aviso sobre .NET en el ZIP de Windows\n\n```text\n{dotnet}\n```\n"


def tagged_commit(repository, tag):
    """What the tag points to, or None if it does not exist."""
    refs = json.loads(gh("api", f"repos/{repository}/git/matching-refs/tags/{tag}"))
    return next((ref["object"]["sha"] for ref in refs if ref["ref"] == f"refs/tags/{tag}"), None)


def releases(repository, tag):
    pages = json.loads(gh("api", "--paginate", "--slurp", f"repos/{repository}/releases?per_page=100"))
    return [release for page in pages for release in page if release["tag_name"] == tag]


def own_drafts(repository, tag):
    return [release for release in releases(repository, tag) if release["draft"] and release["author"]["login"] == AUTHOR]


def say(message):
    print(f"::notice title=Release::{message}")
    if summary := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(summary, "a", encoding="utf-8") as output:
            output.write(message + "\n")


def plan(root, repository):
    """Whether the version has no tag yet. If so, its summary has to be ready."""
    tag = "v" + read_version((root / "game/project.godot").read_text(encoding="utf-8"))
    if tagged_commit(repository, tag):
        say(f"{tag} already has a tag, so nothing is published and the tag stays where it is.")
        return False
    _, prerelease = read_summary(root, tag)
    say(f"{tag} has no tag yet. Integrating it in main publishes it" + (" as a pre-release." if prerelease else "."))
    return True


def publish(root, repository, commit, folder):
    tag = "v" + read_version((root / "game/project.godot").read_text(encoding="utf-8"))
    if tagged_commit(repository, tag):
        say(f"{tag} already has a tag, so nothing is published and the tag stays where it is.")
        return
    summary, prerelease = read_summary(root, tag)
    packages = [folder / name for name in PACKAGES]
    digests = {path.name: "sha256:" + hashlib.sha256(path.read_bytes()).hexdigest() for path in packages}

    for draft in own_drafts(repository, tag):
        print(f"Deleting the draft {draft['id']} of an attempt that did not finish.")
        gh("api", "-X", "DELETE", f"repos/{repository}/releases/{draft['id']}")
    with tempfile.TemporaryDirectory() as temp:
        text = Path(temp, "notes.md")
        text.write_text(notes(root, summary), encoding="utf-8")
        gh("release", "create", tag, *map(str, packages), "--repo", repository, "--draft", "--target", commit, "--title", tag,
           "--notes-file", str(text), "--generate-notes", *(["--prerelease"] if prerelease else []))

    drafts = own_drafts(repository, tag)
    if len(drafts) != 1:
        raise ValueError(f"There are {len(drafts)} drafts of {tag}, not 1. Run the workflow again.")
    uploaded = {asset["name"]: asset["digest"] for asset in drafts[0]["assets"] if asset["state"] == "uploaded"}
    if uploaded != digests:
        raise ValueError(f"The draft of {tag} does not have the packages that were tested. Run the workflow again.")
    # With a tag that someone created meanwhile, GitHub would publish the release on it.
    if tagged_commit(repository, tag):
        raise ValueError(f"Someone created the tag {tag} meanwhile. Nothing was published.")
    # The only step that others can see. It creates the tag.
    gh("api", "-X", "PATCH", f"repos/{repository}/releases/{drafts[0]['id']}", "-F", "draft=false")
    if tagged_commit(repository, tag) != commit:
        raise ValueError(f"The tag {tag} is not in {commit}. Check the release by hand.")
    say(f"Published https://github.com/{repository}/releases/tag/{tag} from {commit}.")


def main():
    repository = os.environ["GITHUB_REPOSITORY"]
    if sys.argv[1:] == ["plan"]:
        new = plan(ROOT, repository)
        if output := os.environ.get("GITHUB_OUTPUT"):
            with open(output, "a", encoding="utf-8") as file:
                file.write(f"new={str(new).lower()}\n")
    elif len(sys.argv) == 3 and sys.argv[1] == "publish":
        publish(ROOT, repository, os.environ["GITHUB_SHA"], Path(sys.argv[2]))
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    try:
        main()
    except (RuntimeError, ValueError) as error:
        print(f"::error title=Release::{error}")
        sys.exit(1)
