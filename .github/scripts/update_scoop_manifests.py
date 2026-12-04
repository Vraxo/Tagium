#!/usr/bin/env python3
"""Update Scoop manifests using hashes read from published release sidecars."""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

VERSION_RE = re.compile(r"^\d+\.\d+\.\d+$")
HASH_RE = re.compile(r"^[a-fA-F0-9]{64}$")


def version_key(version: str) -> tuple[int, int, int]:
    if not VERSION_RE.fullmatch(version):
        raise ValueError(f"not a release version: {version!r}")
    major, minor, patch = (int(part) for part in version.split("."))
    return major, minor, patch


def validate_hash(value: str, label: str) -> str:
    if not HASH_RE.fullmatch(value):
        raise ValueError(f"{label} must be a 64-character SHA-256 hex digest")
    return value.lower()


def update_standalone_manifest(
    path: Path, version: str, sha256: str, include_cli: bool
) -> tuple[bool, bool]:
    """Update the existing default manifest, preserving its formatting.

    Returns (changed, skipped_as_newer).
    """
    src = path.read_text(encoding="utf-8")
    version_match = re.search(r'"version":\s*"([^\"]+)"', src)
    if not version_match:
        raise ValueError(f"version field not found in {path}")

    current_version = version_match.group(1)
    if version_key(current_version) > version_key(version):
        print(
            f"standalone manifest already at {current_version} "
            f"(newer than {version}); nothing to do"
        )
        return False, True

    changed = False
    if version_key(current_version) < version_key(version):
        src = (
            src[: version_match.start()]
            + f'"version": "{version}"'
            + src[version_match.end() :]
        )
        changed = True
        print(f"standalone version bumped {current_version} -> {version}")
    else:
        print(f"standalone version already at {version}; repairing URL/hash if needed")

    url_pattern = re.compile(
        r"releases/download/v\d+(?:\.\d+){2}/tagium-\d+(?:\.\d+){2}-win-x64\.zip"
    )
    url_match = url_pattern.search(src)
    if not url_match:
        raise ValueError(f"standalone download URL not found in {path}")
    expected_url = f"releases/download/v{version}/tagium-{version}-win-x64.zip"
    if url_match.group(0) != expected_url:
        src = src[: url_match.start()] + expected_url + src[url_match.end() :]
        changed = True
        print(f"standalone URL updated to v{version}")
    else:
        print(f"standalone URL already matches v{version}")

    hash_match = re.search(r'"hash":\s*"([a-fA-F0-9]{64})"', src)
    if not hash_match:
        raise ValueError(
            f"literal standalone hash not found in {path}; "
            "the autoupdate hash URL is not the literal architecture hash"
        )
    if hash_match.group(1).lower() != sha256:
        src = src[: hash_match.start(1)] + sha256 + src[hash_match.end(1) :]
        changed = True
        print("standalone hash updated from the published release sidecar")
    else:
        print("standalone hash already matches the published sidecar")

    if include_cli:
        bin_match = re.search(r"(?m)^([ \t]*)\"bin\":[ \t]*.*$", src)
        if not bin_match:
            raise ValueError(f"bin field not found in {path}")
        desired_bin = r'"bin": [["cli\\tagium.exe", "tagium"]],'
        if bin_match.group(0).strip() != desired_bin:
            src = (
                src[: bin_match.start()]
                + bin_match.group(1)
                + desired_bin
                + src[bin_match.end() :]
            )
            changed = True
            print("Scoop shim 'tagium' now targets cli\\tagium.exe")
        else:
            print("standalone CLI shim already configured")

    # Guard against a partial or malformed edit before writing the manifest.
    manifest = json.loads(src)
    archive_url = manifest["architecture"]["64bit"]["url"]
    archive_hash = manifest["architecture"]["64bit"]["hash"]
    if archive_url != f"https://github.com/Vraxo/Tagium/{expected_url}":
        raise ValueError("standalone URL coherence check failed")
    if archive_hash.lower() != sha256:
        raise ValueError("standalone hash coherence check failed")
    if include_cli and manifest.get("bin") != [[r"cli\tagium.exe", "tagium"]]:
        raise ValueError("standalone CLI shim coherence check failed")

    if changed:
        path.write_text(src, encoding="utf-8")
    return changed, False


def make_framework_dependent_manifest(
    path: Path,
    standalone_path: Path,
    version: str,
    sha256: str,
) -> bool:
    """Create or update the optional framework-dependent Scoop package."""
    if path.exists():
        manifest = json.loads(path.read_text(encoding="utf-8"))
        current_version = manifest.get("version")
        if not isinstance(current_version, str):
            raise ValueError(f"version field not found in {path}")
        if version_key(current_version) > version_key(version):
            print(
                f"framework-dependent manifest already at {current_version} "
                f"(newer than {version}); leaving it unchanged"
            )
            return False
        print(f"updating framework-dependent manifest from {current_version}")
    else:
        manifest = json.loads(standalone_path.read_text(encoding="utf-8"))
        print("creating framework-dependent manifest from the published asset")

    archive_name = f"tagium-{version}-win-x64-framework-dependent.zip"
    manifest["version"] = version
    description = manifest.get("description", "Desktop media library and file tagger for Windows")
    description = re.sub(r" \(framework-dependent; requires .NET 11 runtime\)$", "", description)
    manifest["description"] = f"{description} (framework-dependent; requires .NET 11 runtime)"
    manifest.setdefault("architecture", {}).setdefault("64bit", {}).update(
        {
            "url": f"https://github.com/Vraxo/Tagium/releases/download/v{version}/{archive_name}",
            "hash": sha256,
        }
    )
    manifest["bin"] = [[r"cli\tagium.exe", "tagium-fdd"]]
    manifest["shortcuts"] = [["Tagium.exe", "Tagium (Framework Dependent)"]]
    manifest["notes"] = (
        "Requires the .NET 11 runtime (x64) and WebView2 Runtime for the GUI. "
        "Library data lives in %LOCALAPPDATA%\\Tagium and is kept on uninstall. "
        "The release is unsigned; SmartScreen may warn on first launch "
        "(More info -> Run anyway)."
    )
    manifest["autoupdate"] = {
        "url": "https://github.com/Vraxo/Tagium/releases/download/v$version/"
        "tagium-$version-win-x64-framework-dependent.zip",
        "hash": {
            "url": "https://github.com/Vraxo/Tagium/releases/download/v$version/"
            "tagium-$version-win-x64-framework-dependent.zip.sha256"
        },
    }

    expected_url = (
        f"https://github.com/Vraxo/Tagium/releases/download/v{version}/{archive_name}"
    )
    if manifest["architecture"]["64bit"]["url"] != expected_url:
        raise ValueError("framework-dependent URL coherence check failed")
    if manifest["architecture"]["64bit"]["hash"].lower() != sha256:
        raise ValueError("framework-dependent hash coherence check failed")
    if manifest["bin"] != [[r"cli\tagium.exe", "tagium-fdd"]]:
        raise ValueError("framework-dependent CLI shim coherence check failed")

    rendered = json.dumps(manifest, indent=2, ensure_ascii=False) + "\n"
    if path.exists() and path.read_text(encoding="utf-8") == rendered:
        print("framework-dependent manifest already up to date")
        return False
    path.write_text(rendered, encoding="utf-8")
    print(f"framework-dependent manifest updated to v{version}")
    return True


def update_manifests(
    bucket_dir: Path,
    version: str,
    standalone_hash: str,
    include_cli: bool,
    framework_dependent_hash: str | None = None,
) -> bool:
    version_key(version)
    standalone_hash = validate_hash(standalone_hash, "standalone hash")
    if framework_dependent_hash is not None:
        framework_dependent_hash = validate_hash(
            framework_dependent_hash, "framework-dependent hash"
        )
    standalone_path = bucket_dir / "tagium.json"
    if not standalone_path.is_file():
        raise ValueError(f"manifest not found: {standalone_path}")

    changed, skipped_as_newer = update_standalone_manifest(
        standalone_path, version, standalone_hash, include_cli
    )
    if skipped_as_newer:
        return False

    if framework_dependent_hash is not None:
        fdd_changed = make_framework_dependent_manifest(
            bucket_dir / "tagium-fdd.json",
            standalone_path,
            version,
            framework_dependent_hash,
        )
        changed = changed or fdd_changed

    return changed


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bucket-dir", type=Path, default=Path("bucket"))
    parser.add_argument("--version", required=True)
    parser.add_argument("--standalone-hash", required=True)
    parser.add_argument("--include-cli", choices=("true", "false"), required=True)
    parser.add_argument("--framework-dependent-hash")
    args = parser.parse_args(argv)

    try:
        changed = update_manifests(
            args.bucket_dir,
            args.version,
            args.standalone_hash,
            args.include_cli == "true",
            args.framework_dependent_hash,
        )
    except (OSError, ValueError, json.JSONDecodeError) as exc:
        print(f"manifest update failed: {exc}", file=sys.stderr)
        return 1

    if not changed:
        print("no manifest changes")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
