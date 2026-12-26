import hashlib
import json
import os
import re
import sys
import urllib.request
import zipfile
from datetime import datetime, timezone
from pathlib import Path

root = Path(__file__).resolve().parents[1]
meta = json.loads((root / "meta.json").read_text(encoding="utf-8-sig"))
version = meta["version"]
tag = "v" + version
repo = "gobliiins-pixels/jellyfin-library-pin"
out = root / "dist"
out.mkdir(exist_ok=True)
archive = out / "LibraryPIN.zip"
dll = root / "bin/Release/net10.0/Jellyfin.Plugin.LibraryPin.dll"
if not dll.exists():
    sys.exit("Build the project first.")

def notes_for(v):
    text = (root / "CHANGELOG.md").read_text(encoding="utf-8-sig")
    match = re.search(r"^## " + re.escape(v) + r"\s*\n(.*?)(?=^## |\Z)", text, re.M | re.S)
    return match.group(1).strip() if match else "See GitHub release notes."

def version_key(v):
    return tuple(int(part) for part in v.split("."))

def read_url(url, api=False):
    headers = {"User-Agent": "LibraryPIN-release"}
    token = os.environ.get("GH_TOKEN") or os.environ.get("GITHUB_TOKEN")
    if api and token:
        headers["Authorization"] = "Bearer " + token
    with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=30) as response:
        return json.load(response)

with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as z:
    for source, name in [(dll, dll.name), (root / "meta.json", "meta.json"), (root / "logo.png", "logo.png")]:
        z.write(source, f"LibraryPin_{version}/{name}")
checksum = hashlib.md5(archive.read_bytes()).hexdigest()
versions = [{
    "version": version, "changelog": notes_for(version),
    "targetAbi": meta["targetAbi"],
    "sourceUrl": f"https://github.com/{repo}/releases/download/{tag}/LibraryPIN.zip",
    "checksum": checksum, "timestamp": datetime.now(timezone.utc).isoformat()
}]
# Published releases are immutable sources for older packages. Do not silently
# discard history if GitHub is unavailable.
releases = read_url(f"https://api.github.com/repos/{repo}/releases?per_page=100", api=True)
seen = {version}
for release in releases:
    old_tag = release["tag_name"]
    if release["draft"] or release["prerelease"] or not re.fullmatch(r"v\d+\.\d+\.\d+\.\d+", old_tag):
        continue
    old_version = old_tag[1:]
    if old_version in seen or version_key(old_version) >= version_key(version):
        continue
    asset = next((a for a in release["assets"] if a["name"] == "manifest.json"), None)
    if not asset:
        raise RuntimeError(f"Missing manifest for {old_tag}")
    previous = read_url(asset["browser_download_url"])[0]
    if previous["guid"] != meta["guid"]:
        raise RuntimeError(f"Unexpected plugin GUID in {old_tag}")
    for entry in previous["versions"]:
        v = entry["version"]
        if v not in seen and version_key(v) < version_key(version):
            entry["changelog"] = notes_for(v)
            versions.append(entry)
            seen.add(v)
manifest = [{
    "guid": meta["guid"], "name": meta["name"],
    "description": meta["description"], "overview": meta["overview"],
    "owner": meta["owner"], "category": meta["category"],
    "imageUrl": f"https://raw.githubusercontent.com/{repo}/main/logo.png",
    "versions": sorted(versions, key=lambda x: version_key(x["version"]), reverse=True)
}]
(out / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
