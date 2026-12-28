#!/usr/bin/env python3
"""Publishes the version in game/project.godot from GitHub Actions. .github/workflows/release.yml runs it.

    python3 tools/publish_release.py plan
    python3 tools/publish_release.py publish <folder with both packages>

"plan" says whether that version still has to be published, and checks its summary. "publish" creates the
release as a draft, which has no tag, and publishes it only once it is complete. GitHub creates the tag in
that last step, so a failure before it leaves nothing that prevents another attempt. If GitHub does not
answer in that step, it looks at whether the release is there.
"""
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import time

ROOT = Path(__file__).resolve().parents[1]
PACKAGES = ("FE4-linux-x86_64.zip", "FE4-windows-x86_64.zip")
NOT_PLAYABLE = "<!-- pre-release -->"
# Only its own drafts are deleted, never one that a person is writing.
AUTHOR = "github-actions[bot]"
# To see the new release after publishing it, 3 seconds apart.
ATTEMPTS = 20


def gh(*args, data=None):
    if data is not None:
        args += ("--input", "-")
    result = subprocess.run(["gh", *args], input=None if data is None else json.dumps(data), stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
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
    lines = text.splitlines()
    summary = "\n".join(line for line in lines if line.strip() != NOT_PLAYABLE).strip()
    if not summary:
        raise ValueError(f"docs/releases/{tag}.md is empty. Write there, in Spanish, what this version brings.")
    return summary, any(line.strip() == NOT_PLAYABLE for line in lines)


def notes(root, summary):
    dotnet = (root / "licenses/dotnet-windows.txt").read_text(encoding="utf-8").strip()
    return f"{summary}\n\n## Aviso sobre .NET en el ZIP de Windows\n\n```text\n{dotnet}\n```\n"


def tagged_commit(repository, tag):
    """What the tag points to, or None if it does not exist."""
    refs = json.loads(gh("api", f"repos/{repository}/git/matching-refs/tags/{tag}"))
    return next((ref["object"]["sha"] for ref in refs if ref["ref"] == f"refs/tags/{tag}"), None)


def own_drafts(repository, tag):
    pages = json.loads(gh("api", "--paginate", "--slurp", f"repos/{repository}/releases?per_page=100"))
    return [release for page in pages for release in page
            if release["tag_name"] == tag and release["draft"] and release["author"]["login"] == AUTHOR]


def wait_until_published(repository, tag, draft):
    """The commit of the new tag. GitHub may publish and still not answer, or give the old answer for a while."""
    for attempt in range(ATTEMPTS):
        if attempt:
            time.sleep(3)
        try:
            commit = tagged_commit(repository, tag)
            if commit and not json.loads(gh("api", draft))["draft"]:
                return commit
            problem = "the release is still a draft" if commit else "the tag does not appear"
        except (RuntimeError, ValueError) as error:
            # An answer that is not JSON is a ValueError.
            problem = str(error)
    raise ValueError(f"GitHub did not confirm that {tag} was published: {problem}. Look at the releases, and run this job "
                     "again if it is not there. If it is, running it again changes nothing.")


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
    # From here on it goes by its number, because the list of releases can take a while to show a new draft.
    fields = {"tag_name": tag, "target_commitish": commit, "name": tag, "body": notes(root, summary), "draft": True,
              "prerelease": prerelease, "generate_release_notes": True}
    draft = f"repos/{repository}/releases/{json.loads(gh('api', '-X', 'POST', f'repos/{repository}/releases', data=fields))['id']}"
    for path in packages:
        gh("api", "-X", "POST", f"https://uploads.github.com/{draft}/assets?name={path.name}", "-H", "Content-Type: application/zip",
           "--input", str(path))

    uploaded = {asset["name"]: asset["digest"] for asset in json.loads(gh("api", draft))["assets"] if asset["state"] == "uploaded"}
    if uploaded != digests:
        raise ValueError(f"The draft of {tag} does not have the packages that were tested. Run the workflow again.")
    # With a tag that someone created meanwhile, GitHub would publish the release on it.
    if tagged_commit(repository, tag):
        raise ValueError(f"Someone created the tag {tag} meanwhile. Nothing was published.")
    # The only step that others can see. It creates the tag.
    try:
        gh("api", "-X", "PATCH", draft, data={"draft": False})
    except RuntimeError as error:
        print(f"{error}\nChecking whether it was published anyway.")
    if wait_until_published(repository, tag, draft) != commit:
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
