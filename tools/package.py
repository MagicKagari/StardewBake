"""Build the SMAPI ZIP in artifacts/. Never deploy or modify releases/."""
from hashlib import sha256
import json
from pathlib import Path
import xml.etree.ElementTree as ET
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "src" / "StardewBake"
OUTPUT = ROOT / "artifacts"
FILES = ("StardewBake.dll", "manifest.json", "config.json", "i18n/default.json", "i18n/zh.json")


def package():
    manifest = json.loads((SRC / "manifest.json").read_bytes())
    version = ET.parse(SRC / "StardewBake.csproj").findtext(".//Version")
    if (manifest["Version"] != version or manifest["UniqueID"] != "MagicKagari.StardewBake"
            or manifest["EntryDll"] != FILES[0]):
        raise ValueError("Manifest and project disagree")
    dll = SRC / "bin" / "Release" / "net6.0" / FILES[0]
    if any(p.stat().st_mtime_ns > dll.stat().st_mtime_ns for p in SRC.glob("*.cs")):
        raise ValueError("Rebuild the release DLL before packaging")
    payload = {name: (dll if name == FILES[0] else SRC / name).read_bytes() for name in FILES}
    payload["LICENSE"] = (ROOT / "LICENSE").read_bytes()
    json.loads(payload["config.json"])
    staging = OUTPUT / "StardewBake"
    staging.mkdir(parents=True, exist_ok=True)
    if staging.resolve() != staging or any(
            p.is_symlink() or (p.is_file() and p.relative_to(staging).as_posix() not in payload)
            for p in staging.rglob("*")):
        raise ValueError("Unexpected staging directory or leftover files")
    archive = OUTPUT / f"StardewBake-{version}-win-x64.zip"
    with ZipFile(archive, "w") as z:
        for name, data in payload.items():
            (staging / name).parent.mkdir(exist_ok=True)
            (staging / name).write_bytes(data)
            entry = ZipInfo("StardewBake/" + name, (2026, 1, 1, 0, 0, 0))
            z.writestr(entry, data, compress_type=ZIP_DEFLATED)
    with ZipFile(archive) as z:
        if (z.testzip() or z.namelist() != ["StardewBake/" + k for k in payload]
                or any(z.read("StardewBake/" + k) != data for k, data in payload.items())):
            raise RuntimeError("Archive verification failed")
    digest = sha256(archive.read_bytes()).hexdigest()
    archive.with_suffix(".zip.sha256").write_text(f"{digest}  {archive.name}\n", encoding="ascii")
    print("Built", archive.name, "SHA-256", digest)


if __name__ == "__main__":
    package()
