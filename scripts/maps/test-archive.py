#!/usr/bin/env python3
"""Verify manifest and real HTTP fixture controls without external services."""
from contextlib import contextmanager
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

OPS = Path(__file__).resolve().parent
FIXTURE = OPS.parents[1] / "apps/frontend/tests/fixtures/maps/ci-v4/manifest.json"
SITE = "https://momap.online"
PY = sys.executable


def protobuf_fields(data):
    offset = 0

    def varint():
        nonlocal offset
        result = shift = 0
        while True:
            octet = data[offset]
            offset += 1
            result |= (octet & 127) << shift
            if octet < 128:
                return result
            shift += 7

    while offset < len(data):
        key = varint()
        if key & 7 == 0:
            yield key >> 3, varint()
        elif key & 7 == 2:
            width = varint()
            yield key >> 3, data[offset:offset + width]
            offset += width
        else:
            raise ValueError("Unexpected glyph protobuf field.")


def invoke(*args):
    return subprocess.run([PY, str(OPS / "archive.py"), *map(str, args)], capture_output=True, text=True)


@contextmanager
def range_server():
    with subprocess.Popen([PY, str(OPS / "range-server.py"), str(FIXTURE), "--port", "0", "--site", SITE],
                          stdout=subprocess.PIPE, text=True) as server:
        try:
            yield "http://127.0.0.1:" + server.stdout.readline().strip()
        finally:
            server.terminate()
            server.wait(timeout=5)


class ArchiveTests(unittest.TestCase):
    def test_hungarian_glyphs_are_present_in_distributed_range(self):
        font = OPS.parents[1] / "apps/frontend/src/assets/map-glyphs/Noto Sans Regular/256-511.pbf"
        ids = []
        for field, fontstack in protobuf_fields(font.read_bytes()):
            if field == 1:
                for tag, glyph in protobuf_fields(fontstack):
                    if tag == 3:
                        ids.extend(value for key, value in protobuf_fields(glyph) if key == 1)
        self.assertTrue({ord(letter) for letter in "őűŐŰ"} <= set(ids))

    def test_hash_and_object_path(self):
        self.assertEqual(invoke("verify", FIXTURE).returncode, 0)
        with tempfile.TemporaryDirectory() as location:
            target = Path(location)
            shutil.copytree(FIXTURE.parent, target, dirs_exist_ok=True)
            index = target / "manifest.json"
            manifest = json.loads(index.read_text())
            manifest["object"] = "../archive.pmtiles"
            index.write_text(json.dumps(manifest))
            self.assertNotEqual(invoke("verify", index).returncode, 0)

    def test_concurrent_ranges_full_checksum_and_cors(self):
        with range_server() as base:
            good = invoke("check-http", FIXTURE, "--origin", base, "--site", SITE, "--full")
            self.assertEqual(good.returncode, 0, good.stderr)
            denied = invoke("check-http", FIXTURE, "--origin", base, "--site", "https://unrelated.example")
            self.assertNotEqual(denied.returncode, 0)

    def test_retention_protects_active_and_rollback(self):
        with tempfile.TemporaryDirectory() as location:
            target = Path(location)
            for index in ("active", "rollback", "older"):
                folder = target / index
                shutil.copytree(FIXTURE.parent, folder)
                current = folder / "manifest.json"
                manifest = json.loads(current.read_text())
                manifest["release"] = index
                manifest["object"] = f"maps/{index}/{manifest['sha256']}.pmtiles"
                current.write_text(json.dumps(manifest))
            result = invoke("retention", "--output", target, "--active", "active", "--rollback", "rollback", "--keep", "2")
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertIn("maps/older/", result.stdout)
            self.assertNotIn("maps/rollback/", result.stdout)
            self.assertTrue((target / "older").is_dir())


if __name__ == "__main__":
    unittest.main()
