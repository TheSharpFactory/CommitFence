#!/bin/sh
set -eu

# Installs the CommitFence command-line tool from GitHub Releases.
# Verifies the signed SHA256SUMS.txt before trusting checksums or unpacking.

PUBLIC_KEY_PEM='-----BEGIN PUBLIC KEY-----
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEdAF38ZXsmQZFsN2qojcLUpeG+RYX
2kKxAV7mX8iIBP1Ak74cR9CP9eKFpDwNTwdimBkzkLpGyGBRZ67Q3EYlDg==
-----END PUBLIC KEY-----'

RELEASE_BASE="https://github.com/TheSharpFactory/CommitFence/releases"

fail() {
    printf 'Error: %s\n' "$1" >&2
    exit 1
}

usage() {
    cat <<'EOF'
Usage: install-commitfence.sh [--version <version>] [--dir <folder>] [--source-dir <folder>]
       install-commitfence.sh [version [folder]]

Downloads the CommitFence CLI release for Linux x64, macOS x64, or macOS arm64,
verifies SHA256SUMS.txt with CommitFence's public key, checks the archive's
SHA-256 checksum, unpacks it, and prints the install folder and version.

The CLI needs the .NET 11 runtime (a .NET 11 SDK includes it). To review C# code
it also needs the .NET SDK (for its reference assemblies) and Git. The runtime
must be in its usual folder, in the folder named in /etc/dotnet/install_location,
or in the folder DOTNET_ROOT names. The new CLI is started once before it
replaces anything; if it cannot start, nothing is installed and an earlier
install stays as it was.

Options:
  -v, --version <version>    Release version to install (e.g. 1.0.0.8). Default: latest.
  -d, --dir, --target <dir>  Target folder. Default: $RUNNER_TEMP/commitfence when
                             RUNNER_TEMP is set, or $HOME/.commitfence otherwise.
      --source-dir <dir>     Read SHA256SUMS.txt, SHA256SUMS.txt.sig, and the archive
                             from a local folder instead of downloading from GitHub.
  -h, --help                 Show this help message.
EOF
}

require_arg() {
    if [ "$#" -lt 2 ] || [ -z "$2" ]; then
        fail "Option $1 requires a value."
    fi
}

compute_sha256() {
    if command -v sha256sum >/dev/null 2>&1; then
        sha256sum "$1" | awk '{ print tolower($1) }'
    elif command -v shasum >/dev/null 2>&1; then
        shasum -a 256 "$1" | awk '{ print tolower($1) }'
    elif command -v openssl >/dev/null 2>&1; then
        openssl dgst -sha256 "$1" | awk '{ print tolower($NF) }'
    else
        fail "No SHA-256 tool found (expected sha256sum, shasum, or openssl)."
    fi
}

download_file() {
    if command -v curl >/dev/null 2>&1; then
        if ! curl -fsSL --retry 3 --connect-timeout 30 -o "$2" "$1"; then
            fail "Failed to download $1."
        fi
    elif command -v wget >/dev/null 2>&1; then
        if ! wget -q -O "$2" "$1"; then
            fail "Failed to download $1."
        fi
    else
        fail "Neither curl nor wget is installed."
    fi
}

fetch_artifact() {
    artifact_name="$1"
    dest_path="$2"

    if [ -n "$source_dir" ]; then
        if [ ! -f "$source_dir/$artifact_name" ]; then
            fail "Missing local release file: $source_dir/$artifact_name."
        fi
        cp "$source_dir/$artifact_name" "$dest_path"
    else
        download_file "$download_base/$artifact_name" "$dest_path"
    fi
}

version=""
target_dir=""
source_dir=""
has_version=0
has_dir=0
pos_count=0

while [ "$#" -gt 0 ]; do
    case "$1" in
        -h|--help)
            usage
            exit 0
            ;;
        -v|--version)
            require_arg "$@"
            version="$2"
            has_version=1
            shift 2
            ;;
        --version=*)
            version="${1#*=}"
            has_version=1
            shift
            ;;
        -d|--dir|--target)
            require_arg "$@"
            target_dir="$2"
            has_dir=1
            shift 2
            ;;
        --dir=*|--target=*)
            target_dir="${1#*=}"
            has_dir=1
            shift
            ;;
        --source-dir)
            require_arg "$@"
            source_dir="$2"
            shift 2
            ;;
        --source-dir=*)
            source_dir="${1#*=}"
            shift
            ;;
        --)
            shift
            while [ "$#" -gt 0 ]; do
                pos_count=$((pos_count + 1))
                if [ "$pos_count" -eq 1 ] && [ "$has_version" -eq 0 ]; then
                    version="$1"
                elif [ "$pos_count" -eq 2 ] && [ "$has_dir" -eq 0 ]; then
                    target_dir="$1"
                else
                    fail "Unexpected argument: $1"
                fi
                shift
            done
            ;;
        -*)
            fail "Unknown option: $1"
            ;;
        *)
            pos_count=$((pos_count + 1))
            if [ "$pos_count" -eq 1 ] && [ "$has_version" -eq 0 ]; then
                version="$1"
            elif [ "$pos_count" -eq 2 ] && [ "$has_dir" -eq 0 ]; then
                target_dir="$1"
            else
                fail "Unexpected argument: $1"
            fi
            shift
            ;;
    esac
done

os_name=$(uname -s)
arch_name=$(uname -m)
package_name=""
system_name=""
runtime_folder=""

case "$os_name:$arch_name" in
    Linux:x86_64|Linux:amd64)
        package_name="commitfence-cli-linux-x64.tar.gz"
        system_name="Linux x64"
        runtime_folder="/usr/share/dotnet or /usr/lib/dotnet"
        ;;
    Darwin:x86_64)
        package_name="commitfence-cli-osx-x64.tar.gz"
        system_name="macOS x64"
        runtime_folder="/usr/local/share/dotnet"
        ;;
    Darwin:arm64|Darwin:aarch64)
        package_name="commitfence-cli-osx-arm64.tar.gz"
        system_name="macOS arm64"
        runtime_folder="/usr/local/share/dotnet"
        ;;
    *)
        fail "No CommitFence CLI download is available for this system ($os_name $arch_name). Supported systems: Linux x64, macOS x64, macOS arm64 (use install-commitfence.ps1 on Windows)."
        ;;
esac

command -v openssl >/dev/null 2>&1 || fail "openssl is required to verify the release signature."
command -v tar >/dev/null 2>&1 || fail "tar is required to unpack the release archive."

if [ -z "$source_dir" ]; then
    if ! command -v curl >/dev/null 2>&1 && ! command -v wget >/dev/null 2>&1; then
        fail "curl or wget is required to download CommitFence."
    fi
fi

if [ -z "$version" ] || [ "$version" = "latest" ]; then
    download_base="$RELEASE_BASE/latest/download"
else
    case "$version" in
        v*|V*) version="${version#?}" ;;
    esac
    case "$version" in
        ''|*[!0-9.]*|.*|*.|*..*)
            fail "Invalid version '$version'. Expected a version like 1.0.0.8."
            ;;
    esac
    download_base="$RELEASE_BASE/download/v$version"
fi

if [ -z "$target_dir" ]; then
    if [ -n "${RUNNER_TEMP:-}" ]; then
        target_dir="$RUNNER_TEMP/commitfence"
    elif [ -n "${HOME:-}" ]; then
        target_dir="$HOME/.commitfence"
    else
        fail "No target folder was given, and neither RUNNER_TEMP nor HOME is set."
    fi
fi

tmp_dir=$(mktemp -d "${TMPDIR:-/tmp}/commitfence-install.XXXXXX")
stage_dir=""
created_target=""
installed=0
cleanup() {
    if [ -n "$stage_dir" ]; then
        rm -rf "$stage_dir"
    fi
    rm -rf "$tmp_dir"
    # a folder this run created for an install that did not happen is removed again, when it is still empty
    if [ "$installed" -eq 0 ] && [ -n "$created_target" ]; then
        rmdir "$created_target" 2>/dev/null || true
    fi
}
on_signal() {
    cleanup
    exit 1
}
trap cleanup EXIT
trap on_signal INT TERM HUP

pub_key_file="$tmp_dir/update-signing-key.pem"
sums_file="$tmp_dir/SHA256SUMS.txt"
sig_file="$tmp_dir/SHA256SUMS.txt.sig"

printf '%s\n' "$PUBLIC_KEY_PEM" > "$pub_key_file"
fetch_artifact "SHA256SUMS.txt" "$sums_file"
fetch_artifact "SHA256SUMS.txt.sig" "$sig_file"

if ! openssl dgst -sha256 -verify "$pub_key_file" -signature "$sig_file" "$sums_file" >/dev/null 2>&1; then
    fail "Signature verification failed for SHA256SUMS.txt. Nothing was installed."
fi

expected_hash=$(awk -v pkg="$package_name" '
    {
        sub(/\r$/, "")
        if (NF == 2) {
            name = $2
            sub(/^\*/, "", name)
            if (name == pkg && length($1) == 64 && $1 ~ /^[0-9a-fA-F]+$/) {
                print tolower($1)
                exit 0
            }
        }
    }
' "$sums_file")

if [ -z "$expected_hash" ]; then
    fail "No SHA-256 checksum for $package_name was found in the signed SHA256SUMS.txt. Nothing was installed."
fi

archive_file="$tmp_dir/$package_name"
fetch_artifact "$package_name" "$archive_file"

actual_hash=$(compute_sha256 "$archive_file")
if [ "$actual_hash" != "$expected_hash" ]; then
    fail "SHA-256 checksum mismatch for $package_name (expected $expected_hash, got $actual_hash). Nothing was installed."
fi

unpack_dir="$tmp_dir/unpacked"
mkdir -p "$unpack_dir"
if ! tar -xzf "$archive_file" -C "$unpack_dir"; then
    fail "Failed to unpack $package_name. Nothing was installed."
fi

if [ ! -f "$unpack_dir/commitfence" ]; then
    fail "The unpacked archive does not contain commitfence. Nothing was installed."
fi

chmod +x "$unpack_dir/commitfence"

if [ ! -d "$target_dir" ]; then
    mkdir -p "$target_dir"
    created_target=$(cd "$target_dir" && pwd)
fi
abs_target=$(cd "$target_dir" && pwd)

# The new CLI is staged inside the target folder and started once there, the way it will run after the install, before
# anything already installed is replaced.
if ! stage_dir=$(mktemp -d "$abs_target/.commitfence-install.XXXXXX"); then
    stage_dir=""
    fail "Cannot write to $abs_target. Nothing was installed."
fi
cp -Rp "$unpack_dir"/. "$stage_dir"/
if ! probe_output=$("$stage_dir/commitfence" --version 2>&1); then
    runtimes=""
    if command -v dotnet >/dev/null 2>&1; then
        runtimes=$(dotnet --list-runtimes 2>/dev/null | grep '^Microsoft.NETCore.App ' || true)
    fi
    if [ -z "$runtimes" ]; then
        runtimes="none found by the dotnet command on PATH"
    fi
    printf 'Error: The new CommitFence CLI cannot start on this machine. Nothing was installed and %s was left as it was.\n' "$abs_target" >&2
    printf 'It needs the .NET 11 runtime (Microsoft.NETCore.App 11.x) for %s. The .NET 11 SDK includes it:\n' "$system_name" >&2
    printf 'https://dotnet.microsoft.com/download/dotnet/11.0\n' >&2
    printf 'If .NET 11 is not in %s, set DOTNET_ROOT to the folder that holds it (the one with the\n' "$runtime_folder" >&2
    printf 'dotnet program), export it, and run this script again. CommitFence needs the same DOTNET_ROOT every time it runs.\n' >&2
    printf 'DOTNET_ROOT: %s\n' "${DOTNET_ROOT:-not set}" >&2
    printf '.NET runtimes: %s\n' "$runtimes" >&2
    printf 'The program said: %s\n' "$(printf '%s\n' "$probe_output" | head -n 6)" >&2
    exit 1
fi

# The program goes first: when it cannot be replaced, the earlier install is still whole. A rename replaces it even while
# an older copy is running. The earlier licenses folder is removed so stale files do not remain.
if ! mv -f "$stage_dir/commitfence" "$abs_target/commitfence"; then
    fail "Cannot replace $abs_target/commitfence. Nothing was installed."
fi
installed=1
rm -rf "$abs_target/licenses"
for entry in "$stage_dir"/* "$stage_dir"/.[!.]*; do
    if [ -e "$entry" ]; then
        mv -f "$entry" "$abs_target"/
    fi
done

if ! reported_version=$("$abs_target/commitfence" --version); then
    fail "Installed to $abs_target, but running commitfence --version failed."
fi

if [ -n "${GITHUB_PATH:-}" ]; then
    printf '%s\n' "$abs_target" >> "$GITHUB_PATH"
fi

printf 'Installed CommitFence %s to %s\n' "$reported_version" "$abs_target"
