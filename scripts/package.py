import hashlib, json, sys, zipfile
from pathlib import Path
from datetime import datetime, timezone

root = Path(__file__).resolve().parents[1]
meta = json.loads((root / "meta.json").read_text())
version = meta["version"]
tag = "v" + version
out = root / "dist"
out.mkdir(exist_ok=True)
archive = out / "LibraryPIN.zip"
dll = root / "bin/Release/net10.0/Jellyfin.Plugin.LibraryPin.dll"
if not dll.exists():
    sys.exit("Build the project first.")
with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as z:
    for source, name in [(dll, dll.name), (root / "meta.json", "meta.json"), (root / "logo.png", "logo.png")]:
        z.write(source, f"LibraryPin_{version}/{name}")
checksum = hashlib.md5(archive.read_bytes()).hexdigest()
manifest = [{
    "guid": meta["guid"], "name": meta["name"],
    "description": meta["description"], "overview": meta["overview"],
    "owner": meta["owner"], "category": meta["category"],
    "imageUrl": "https://raw.githubusercontent.com/gobliiins-pixels/jellyfin-library-pin/main/logo.png",
    "versions": [{
        "version": version, "changelog": "See GitHub release notes.",
        "targetAbi": meta["targetAbi"],
        "sourceUrl": f"https://github.com/gobliiins-pixels/jellyfin-library-pin/releases/download/{tag}/LibraryPIN.zip",
        "checksum": checksum, "timestamp": datetime.now(timezone.utc).isoformat()
    }]
}]
(out / "manifest.json").write_text(json.dumps(manifest, indent=2) + "
")
