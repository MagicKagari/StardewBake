"""Offline checks for the tracked ZIPs and recorded evidence. No game files, SMAPI or network required."""
import csv
import hashlib
import json
from pathlib import Path
import re
import statistics
import tempfile
import unittest
import xml.etree.ElementTree as ET
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
RELEASE = ROOT / "releases" / "StardewBake-0.4.0-win-x64.zip"
SRC = ROOT / "src" / "StardewBake"
FILES = ["StardewBake.dll", "manifest.json", "config.json", "LICENSE"]
ZIP_SHA = "291188c205a4b64747302f503a86892086f53c7192d0eb11dae0a412541ef572"
FROZEN = {
    "manifest.json": "0523d36cce6a0bd2dbe293fd906a3c1f206740c7fefe58fe379118efed9832ba",
    "config.json": "9d14494e31cb5528d23ae5e5e6eab850134fadd4908d1f252dc3d4c4b73d5748",
}
DLL_SHA = "f5eda84a3a2a36a4d7b4e395f1d13da3f2f5ee80c8c1c442600705f6237d3aec"


def rows(file):
    with (ROOT / "docs" / "evidence" / file).open(encoding="utf-8", newline="") as f:
        return list(csv.DictReader(f))


class BetaPackage(unittest.TestCase):
    def test_exact_payload(self):
        self.assertEqual(hashlib.sha256(RELEASE.read_bytes()).hexdigest(), ZIP_SHA)
        self.assertEqual(RELEASE.with_suffix(".zip.sha256").read_text("ascii").split(),
                         [ZIP_SHA, RELEASE.name])
        with ZipFile(RELEASE) as z:
            self.assertIsNone(z.testzip())
            self.assertCountEqual(z.namelist(), ["StardewBake/" + name for name in FILES])
            self.assertEqual(hashlib.sha256(z.read("StardewBake/StardewBake.dll")).hexdigest(), DLL_SHA)
            for name in ("manifest.json", "config.json"):
                self.assertEqual(hashlib.sha256(z.read("StardewBake/" + name)).hexdigest(), FROZEN[name])
            notice = (ROOT / "LICENSE").read_bytes()
            self.assertTrue(notice.startswith(b"MIT License\n\nCopyright (c) 2026 StardewBake contributors\n"))
            self.assertEqual(z.read("StardewBake/LICENSE"), notice)

    def test_manifest_and_defaults(self):
        manifest = json.loads((SRC / "manifest.json").read_bytes())
        project = ET.parse(SRC / "StardewBake.csproj")
        self.assertEqual(manifest["Version"], "0.5.0-alpha.2")
        self.assertEqual(project.findtext(".//Version"), manifest["Version"])
        self.assertEqual(manifest["MinimumApiVersion"], "4.4.0")
        self.assertEqual(manifest["UniqueID"], "MagicKagari.StardewBake")
        self.assertEqual(manifest["EntryDll"], FILES[0])
        self.assertFalse(manifest.get("Dependencies"))
        self.assertEqual(json.loads((SRC / "config.json").read_bytes()),
                         dict(Enabled=True, EnableStartup=True, CacheSizeMiB=64, LogStats=False,
                              BakeImages=False, RebuildBakedImagesAtNextLaunch=False))
        texts = [json.loads((SRC / "i18n" / f"{n}.json").read_text(encoding="utf-8")) for n in ("default", "zh")]
        self.assertEqual(*map(set, texts))

    def test_install_and_remove(self):
        with tempfile.TemporaryDirectory(prefix="StardewBake-check-") as temp:
            root = Path(temp).resolve()
            mods = root / "Mods"
            other = mods / "AnotherMod"
            other.mkdir(parents=True)
            sentinel = other / "config.json"
            sentinel.write_bytes(b'{"unchanged":true}')
            with ZipFile(RELEASE) as z:
                self.assertCountEqual(z.namelist(), ["StardewBake/" + name for name in FILES])
                z.extractall(mods)
            installed = mods / "StardewBake"
            self.assertCountEqual([p.name for p in installed.iterdir()], FILES)
            entry = json.loads((installed / "manifest.json").read_bytes())["EntryDll"]
            self.assertTrue((installed / entry).is_file())
            target = root / "disabled"
            self.assertEqual(installed.resolve(), root / "Mods" / "StardewBake")
            self.assertEqual(target.resolve(), root / "disabled")
            installed.rename(target)
            self.assertEqual(list(mods.iterdir()), [other])
            self.assertEqual(sentinel.read_bytes(), b'{"unchanged":true}')


    def test_current_payload(self):
        version = json.loads((SRC / "manifest.json").read_bytes())["Version"]
        archive = ROOT / "releases" / f"StardewBake-{version}-win-x64.zip"
        self.assertEqual(archive.with_suffix(".zip.sha256").read_text("ascii").split(),
                         [hashlib.sha256(archive.read_bytes()).hexdigest(), archive.name])
        texts = {"manifest.json": SRC, "config.json": SRC, "i18n/default.json": SRC, "i18n/zh.json": SRC, "LICENSE": ROOT}
        with ZipFile(archive) as z:
            self.assertIsNone(z.testzip())
            self.assertCountEqual(z.namelist(), ["StardewBake/" + n for n in ("StardewBake.dll", *texts)])
            for name, folder in texts.items():
                self.assertEqual(z.read("StardewBake/" + name), (folder / name).read_bytes())
        for readme in ("README.md", "README.zh-CN.md"):
            self.assertIn(f"/releases/tag/v{version})", (ROOT / readme).read_text(encoding="utf-8"))

    def test_local_links(self):
        for page in [*ROOT.glob("*.md"), *(ROOT / "docs").glob("*.md")]:
            for link in re.findall(r"\]\(([^)#]+)[^)]*\)", page.read_text(encoding="utf-8")):
                if "://" not in link:
                    self.assertTrue((page.parent / link).exists(), f"{page.name}: {link}")


class RecordedEvidence(unittest.TestCase):
    def test_timing_endpoints(self):
        markers = {"stock": {}, "on": {}, "audit": {}}
        for r in rows("markers.csv"):
            mode, key = r["mode"], r["marker"]
            self.assertNotIn(key, markers[mode])
            markers[mode][key] = int(r["elapsed_us"])
        for mode, t in markers.items():
            self.assertEqual(t["launch"], 0)
            self.assertNotIn("control", t)
            order = [t[k] for k in ("launch", "title", "selection", "loading", "playing",
                                    "save_begin", "save_end", "day_begin", "day_end",
                                    "notice_ready", "finished")]
            self.assertEqual(order, sorted(set(order)))
        # Audit includes readbacks. Leave it out of the timing comparison.
        stock, on = markers["stock"], markers["on"]
        for a, b, expected_us in [
            ("launch", "title", 17102024),
            ("selection", "playing", 66352179),
            ("playing", "notice_ready", 3888962),
            ("launch", "notice_ready", 87292541),
        ]:
            self.assertEqual((stock[b] - stock[a]) - (on[b] - on[a]), expected_us)

    def test_pixel_sequences(self):
        counts = {}
        for p in rows("pixels.csv"):
            name = p["asset"]
            counts[name] = counts.get(name, 0) + 1
            self.assertEqual(int(p["ordinal"]), counts[name])
            self.assertGreater(int(p["width"]), 0)
            self.assertGreater(int(p["height"]), 0)
            self.assertRegex(p["mod_sha256"], r"^[0-9A-F]{64}$")
            self.assertEqual(p["original_sha256"], p["mod_sha256"])
        self.assertEqual(counts, {"Maps/spring_outdoorsTileSheet": 34, "Maps/spring_town": 24,
                                  "Maps/spring_z_extras": 5, "LooseSprites/Cursors": 9,
                                  "LooseSprites/Cursors_1_6": 2})

    def test_cache_counters(self):
        phases = rows("cache.csv")
        self.assertEqual([r["phase"] for r in phases], ["startup", "pre", "world", "post"])
        for r in phases:
            self.assertEqual(int(r["requests"]), sum(int(r[k]) for k in ("hits", "misses", "skipped")))
            self.assertLessEqual(int(r["peakBytes"]), 64 * 1024**2)
        self.assertEqual(sum(int(r["hits"]) for r in phases), 6766)

    def test_repeated_rounds(self):
        runs = rows("rounds.csv")
        modes = {"off", "64", "128", "256"}
        self.assertEqual([int(r["position"]) for r in runs], list(range(1, 17)))
        by_round = [runs[i:i + 4] for i in range(0, 16, 4)]
        for group in by_round + [runs[i::4] for i in range(4)]:
            self.assertEqual({r["mode"] for r in group}, modes)
        total = [{r["mode"]: float(r["launch_notice_s"]) for r in g} for g in by_round]
        medians = {m: round(statistics.median(t[m] for t in total), 2) for m in modes}
        self.assertEqual(medians, {"off": 340.97, "64": 250.41, "128": 251.10, "256": 251.50})
        self.assertTrue(all(t["64"] < t["off"] for t in total))
        for m in ("128", "256"):
            self.assertEqual(sum(t[m] < t["64"] for t in total), 2)
        for name in ("README.md", "docs/VALIDATION.md"):
            text = (ROOT / name).read_text(encoding="utf-8")
            self.assertIn("340.97", text)
            self.assertIn("250.41", text)

        sizes = rows("cache-sizes.csv")
        for r in sizes:
            self.assertEqual(int(r["requests"]), sum(int(r[k]) for k in ("hits", "misses", "skipped")))
            self.assertLessEqual(int(r["peakBytes"]), int(r["limitMiB"]) * 1024**2)
        default = [{k: v for k, v in r.items() if k != "limitMiB"} for r in sizes if r["limitMiB"] == "64"]
        self.assertEqual(default, rows("cache.csv"))


if __name__ == "__main__":
    unittest.main()
