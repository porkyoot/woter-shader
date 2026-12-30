#!/usr/bin/env python3
"""Build VPM .zip, Unity .unitypackage, and GitHub Pages VPM index.json without Unity."""

from __future__ import annotations

import argparse
import hashlib
import io
import json
import re
import tarfile
import zipfile
from dataclasses import dataclass
from pathlib import Path

PACKAGE_INCLUDE_DIRS = [
    "Runtime",
    "Editor",
    "Shaders",
    "Materials",
    "Prefabs",
    "Textures",
    "Udon",
]
PACKAGE_INCLUDE_FILES = ["package.json", "README.md", "README.md.meta", "LICENSE", "LICENSE.meta"]
GUID_RE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)


@dataclass(frozen=True)
class VpmSiteSpec:
    version: str
    repo: str
    zip_name: str
    zip_sha256: str


def _collect_dir_files(root: Path, folder: str) -> list[Path]:
    found: list[Path] = []
    folder_meta = root / f"{folder}.meta"
    if folder_meta.is_file():
        found.append(folder_meta)
    base = root / folder
    if base.is_dir():
        found.extend(p for p in base.rglob("*") if p.is_file())
    return found


def collect_package_files(root: Path) -> list[Path]:
    files = [root / name for name in PACKAGE_INCLUDE_FILES if (root / name).is_file()]
    for folder in PACKAGE_INCLUDE_DIRS:
        files.extend(_collect_dir_files(root, folder))
    return sorted(set(files))


def build_vpm_zip(root: Path, files: list[Path], version: str, out_zip: Path) -> str:
    pkg_data = json.loads((root / "package.json").read_text(encoding="utf-8"))
    pkg_data["version"] = version
    with zipfile.ZipFile(out_zip, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for file_path in files:
            rel = file_path.relative_to(root).as_posix()
            if rel == "package.json":
                zf.writestr(rel, json.dumps(pkg_data, indent=2) + "\n")
            else:
                zf.write(file_path, arcname=rel)
    return hashlib.sha256(out_zip.read_bytes()).hexdigest()


def add_tar_bytes(tf: tarfile.TarFile, arcname: str, payload: bytes) -> None:
    info = tarfile.TarInfo(name=arcname)
    info.size = len(payload)
    info.mode = 0o644
    tf.addfile(info, io.BytesIO(payload))


def build_unitypackage(root: Path, files: list[Path], out_pkg: Path) -> None:
    meta_files = [p for p in files if p.suffix == ".meta"]
    with tarfile.open(out_pkg, "w:gz") as tf:
        for meta_path in meta_files:
            meta_bytes = meta_path.read_bytes()
            match = GUID_RE.search(meta_bytes.decode("utf-8", errors="ignore"))
            if not match:
                continue
            guid = match.group(1).lower()
            asset_path = meta_path.with_suffix("")
            rel_asset = asset_path.relative_to(root).as_posix()
            add_tar_bytes(tf, f"{guid}/pathname", f"Assets/WoterShoder/{rel_asset}".encode("utf-8"))
            add_tar_bytes(tf, f"{guid}/asset.meta", meta_bytes)
            if asset_path.is_file():
                add_tar_bytes(tf, f"{guid}/asset", asset_path.read_bytes())


def write_vpm_site(root: Path, spec: VpmSiteSpec, site_dir: Path) -> None:
    owner, repo_name = spec.repo.split("/", 1)
    index_url = f"https://{owner}.github.io/{repo_name}/index.json"
    zip_url = f"https://github.com/{spec.repo}/releases/download/v{spec.version}/{spec.zip_name}"

    pkg_meta = json.loads((root / "package.json").read_text(encoding="utf-8"))
    pkg_id = pkg_meta["name"]
    pkg_meta["version"] = spec.version
    pkg_meta["url"] = zip_url
    pkg_meta["zipSHA256"] = spec.zip_sha256

    vpm_index = {
        "name": f"{pkg_meta.get('displayName', pkg_id)} VPM Repository",
        "id": f"io.github.{owner}.{repo_name}",
        "url": index_url,
        "author": pkg_meta.get("author", {}).get("name", owner),
        "packages": {pkg_id: {"versions": {spec.version: pkg_meta}}},
    }

    site_dir.mkdir(parents=True, exist_ok=True)
    (site_dir / "index.json").write_text(json.dumps(vpm_index, indent=2) + "\n", encoding="utf-8")
    vcc_link = f"vcc://vpm/addRepo?url=https%3A%2F%2F{owner}.github.io%2F{repo_name}%2Findex.json"
    title = pkg_meta.get("displayName", pkg_id)
    html = (
        "<!doctype html><html lang='en'><head><meta charset='utf-8'>"
        f"<title>{title} — VPM Repository</title>"
        "<style>body{font-family:system-ui,sans-serif;background:#0d1420;color:#e8f4fc;"
        "display:grid;place-items:center;min-height:100vh;margin:0}main{max-width:560px;"
        "padding:2rem;border-radius:16px;background:#142033;box-shadow:0 12px 36px #0006}"
        "a.btn{display:inline-block;margin-top:1rem;padding:.75rem 1.25rem;border-radius:10px;"
        "background:#00b4d8;color:#06121c;font-weight:700;text-decoration:none}"
        "code{background:#09101a;padding:.2rem .4rem;border-radius:6px}</style></head><body><main>"
        f"<h1>{title} v{spec.version}</h1>"
        "<p>Official VRChat Package Manager (ALCOM / VCC) listing.</p>"
        f"<p><strong>VPM URL:</strong> <code>{index_url}</code></p>"
        f"<p><a class='btn' href='{vcc_link}'>Add to ALCOM / VCC</a></p>"
        f"<p><a href='https://github.com/{spec.repo}/releases' style='color:#7ce8ff'>"
        "Download .unitypackage &amp; Releases</a></p></main></body></html>\n"
    )
    (site_dir / "index.html").write_text(html, encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--version", required=True)
    parser.add_argument("--repo", required=True)
    parser.add_argument("--out", default="dist")
    args = parser.parse_args()

    version = args.version.lstrip("v")
    root = Path.cwd()
    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)

    pkg_id = json.loads((root / "package.json").read_text(encoding="utf-8"))["name"]
    files = collect_package_files(root)
    zip_name = f"{pkg_id}-{version}.zip"
    pkg_name = f"{pkg_id}-{version}.unitypackage"

    sha256 = build_vpm_zip(root, files, version, out_dir / zip_name)
    build_unitypackage(root, files, out_dir / pkg_name)
    spec = VpmSiteSpec(version=version, repo=args.repo, zip_name=zip_name, zip_sha256=sha256)
    write_vpm_site(root, spec, out_dir / "site")
    print(f"Built {zip_name} (sha256={sha256[:12]}...) and {pkg_name} from {len(files)} files.")


if __name__ == "__main__":
    main()
