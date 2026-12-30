"""Uploads the downloads of one version to its draft release on GitHub and publishes the release when all are there.

Used by release.yml, which gives the GitHub CLI its token in GH_TOKEN. The draft of the tag must exist already. A run
that stops leaves it a draft; the next run keeps the files that match and replaces the rest. A public release is never
changed.

    python3 -B publish_release.py <owner/repository> <tag> <release notes file> <folder with the downloads>
"""
import hashlib
import json
import os
import subprocess
import sys

EXPECTED_FILES = (
    'CommitFence-linux-x64.tar.gz',
    'CommitFence-osx-arm64.zip',
    'CommitFence-osx-x64.zip',
    'CommitFence-win-arm64.zip',
    'CommitFence-win-x64.zip',
    'SHA256SUMS.txt',
    'SHA256SUMS.txt.sig',
    'commitfence-cli-linux-x64.tar.gz',
    'commitfence-cli-osx-arm64.tar.gz',
    'commitfence-cli-osx-x64.tar.gz',
    'commitfence-cli-win-arm64.zip',
    'commitfence-cli-win-x64.zip',
)
GH_TIMEOUT_SECONDS = 900


def fail(message):
    print('::error::' + ' '.join(message.split()), flush=True)
    sys.exit(1)


def call_api(arguments, body=None):
    command = ['gh', 'api', *arguments]
    try:
        result = subprocess.run(command, input=body, capture_output=True, timeout=GH_TIMEOUT_SECONDS, check=False)
    except subprocess.TimeoutExpired:
        fail(f"{' '.join(command)} did not finish in {GH_TIMEOUT_SECONDS} seconds")
    if result.returncode != 0:
        fail(f"{' '.join(command)} failed: {result.stderr.decode('utf-8', 'replace')}")
    return result.stdout


def read_json(arguments, body=None):
    answer = call_api(arguments, body)
    try:
        return json.loads(answer)
    except ValueError:
        fail(f"gh api {' '.join(arguments)} did not answer with JSON")


def list_items(endpoint):
    """Every item of a list that GitHub answers in pages."""
    items = []
    for page in read_json(['--paginate', '--slurp', endpoint]):
        if not isinstance(page, list):
            fail(f'{endpoint} did not answer with a list')
        for item in page:
            items.append(item)
    return items


def list_assets(repo, release_id):
    return list_items(f'repos/{repo}/releases/{release_id}/assets?per_page=100')


def parse_version(tag):
    """The four numbers of a tag like v1.2.0.0, to compare versions as numbers."""
    parts = tag.removeprefix('v').split('.')
    numbers = []
    for part in parts:
        if part.isascii() and part.isdigit():
            numbers.append(int(part))
    if not tag.startswith('v') or len(parts) != 4 or len(numbers) != 4:
        fail(f"'{tag}' is not a version tag like v1.2.0.0")
    return numbers


def local_files(folder):
    """The size and the SHA-256 of each download, by name."""
    names = sorted(os.listdir(folder))
    if names != sorted(EXPECTED_FILES):
        fail(f"Wrong files in {folder}: {' '.join(names)}")
    files = {}
    for name in names:
        path = os.path.join(folder, name)
        size = os.path.getsize(path)
        if size == 0:
            fail(f'{path} is empty')
        with open(path, 'rb') as f:
            files[name] = (size, 'sha256:' + hashlib.file_digest(f, 'sha256').hexdigest())
    return files


def find_draft(repo, tag):
    """The number of the one draft release of the tag."""
    matches = []
    for release in list_items(f'repos/{repo}/releases?per_page=100'):
        if release['tag_name'] == tag:
            matches.append(release)
    if not matches:
        fail(f'{tag} has no draft release; create it with gh release create {tag} --draft, then run this job again')
    if len(matches) > 1:
        fail(f'{tag} has {len(matches)} releases; expected one draft')
    if matches[0]['draft'] is not True:
        fail(f'The release of {tag} is already public; it was not changed')
    return matches[0]['id']


def require_draft(repo, release_id, tag):
    """Stops unless the release with this number is still the draft of the tag. Runs before every change."""
    release = read_json([f'repos/{repo}/releases/{release_id}'])
    if release['id'] != release_id or release['tag_name'] != tag or release['draft'] is not True:
        fail(f'Release {release_id} is no longer the draft of {tag}')


def asset_problem(asset, local):
    """What is wrong with a file on GitHub, or an empty text when it is the local file."""
    size, digest = local
    if asset['state'] != 'uploaded':
        return f"its state is {asset['state']}"
    if asset['size'] != size:
        return f"it has {asset['size']} bytes instead of {size}"
    if asset['digest'] != digest:
        return f"its digest is {asset['digest']} instead of {digest}"
    return ''


def upload_assets(repo, release_id, tag, folder):
    local = local_files(folder)
    remote = list_assets(repo, release_id)
    for asset in remote:
        if asset['name'] not in local:
            fail(f"The draft of {tag} has an unexpected file: {asset['name']}")

    complete = set()
    for asset in remote:
        name = asset['name']
        problem = asset_problem(asset, local[name])
        if not problem:
            complete.add(name)
            continue
        print(f'Replacing {name}: {problem}', flush=True)
        require_draft(repo, release_id, tag)
        call_api(['--method', 'DELETE', f"repos/{repo}/releases/assets/{asset['id']}"])

    for name in local:
        if name in complete:
            print(f'{name} is already on the draft', flush=True)
            continue
        require_draft(repo, release_id, tag)
        call_api([
            '--method', 'POST', '--header', 'Content-Type: application/octet-stream',
            '--input', os.path.join(folder, name),
            f'https://uploads.github.com/repos/{repo}/releases/{release_id}/assets?name={name}',
        ])
        print(f'Uploaded {name}', flush=True)


def verify_assets(repo, release_id, folder):
    """Stops unless the release holds exactly the local files, all complete."""
    local = local_files(folder)
    remote = list_assets(repo, release_id)
    names = []
    for asset in remote:
        names.append(asset['name'])
    if sorted(names) != sorted(local):
        fail(f"Wrong files on release {release_id}: {' '.join(sorted(names))}")
    for asset in remote:
        problem = asset_problem(asset, local[asset['name']])
        if problem:
            fail(f"{asset['name']} on release {release_id} is wrong: {problem}")


def publish(repo, release_id, tag, notes):
    """Makes the draft public in one request. It becomes the latest release only when no newer version is."""
    version = parse_version(tag)
    latest_tag = read_json([f'repos/{repo}/releases/latest'])['tag_name']
    latest = parse_version(latest_tag)
    if version == latest:
        fail(f'The latest release is already {latest_tag}')
    make_latest = 'true' if version > latest else 'false'
    change = {'draft': False, 'name': f'CommitFence {tag[1:]}', 'body': notes, 'make_latest': make_latest}

    require_draft(repo, release_id, tag)
    endpoint = f'repos/{repo}/releases/{release_id}'
    release = read_json(['--method', 'PATCH', '--input', '-', endpoint], json.dumps(change).encode('utf-8'))
    if release['draft'] is not False:
        fail(f'GitHub did not publish release {release_id}')
    print(f"Published {release['html_url']} (latest: {make_latest})", flush=True)


def main():
    if len(sys.argv) != 5:
        sys.exit(__doc__)
    repo, tag, notes_path, folder = sys.argv[1:]
    with open(notes_path, encoding='utf-8') as f:
        notes = f.read()
    if not notes.strip():
        fail(f'{notes_path} is empty')

    release_id = find_draft(repo, tag)
    upload_assets(repo, release_id, tag, folder)
    verify_assets(repo, release_id, folder)
    publish(repo, release_id, tag, notes)


if __name__ == '__main__':
    main()
