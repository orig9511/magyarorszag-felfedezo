#!/usr/bin/env python3
"""Loopback CI/development server. It serves one verified archive with real HTTP ranges."""
import argparse
from hashlib import file_digest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
from pathlib import Path
import re
import time

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("manifest", type=Path)
parser.add_argument("--port", type=int, default=4174)
parser.add_argument("--site", default="http://127.0.0.1:4173")
parser.add_argument("--delay-ms", type=int, default=0, choices=range(0, 1001), metavar="0..1000")
parser.add_argument("--missing", action="store_true")
args = parser.parse_args()
manifest = json.loads(args.manifest.read_text())
digest = manifest["sha256"]
if not re.fullmatch(r"[a-f0-9]{64}", digest):
    raise SystemExit("Invalid manifest hash")
archive = args.manifest.parent / (digest + ".pmtiles")
size = archive.stat().st_size
with archive.open("rb") as file:
    if file_digest(file, "sha256").hexdigest() != digest or size != manifest["sizeBytes"]:
        raise SystemExit("Fixture fingerprint does not match manifest")
etag = f'"{digest}"'


class RangeHandler(BaseHTTPRequestHandler):
    def cors(self):
        if self.headers.get("Origin") == args.site:
            self.send_header("Access-Control-Allow-Origin", args.site)
            self.send_header("Access-Control-Expose-Headers", "ETag, Accept-Ranges, Content-Range, Content-Length, Cache-Control")
        self.send_header("Vary", "Origin")

    def do_OPTIONS(self):
        if self.path != "/" + manifest["object"] or self.headers.get("Origin") != args.site:
            self.send_error(403)
            return
        self.send_response(204)
        self.cors()
        self.send_header("Access-Control-Allow-Methods", "GET, HEAD")
        self.send_header("Access-Control-Allow-Headers", "Range")
        self.end_headers()

    def do_HEAD(self):
        self.serve_archive(False)

    def do_GET(self):
        self.serve_archive(True)

    def serve_archive(self, body):
        if self.path != "/" + manifest["object"]:
            self.send_error(404)
            return
        if args.missing:
            self.send_response(404)
            self.cors()
            self.end_headers()
            return
        raw_range = self.headers.get("Range")
        match = re.fullmatch(r"bytes=(\d+)-(\d+)", raw_range or "")
        if raw_range and not match:
            self.send_error(416)
            return
        start, end = map(int, match.groups()) if match else (0, size - 1)
        end = min(end, size - 1)
        if not 0 <= start <= end:
            self.send_response(416)
            self.send_header("Content-Range", f"bytes */{size}")
            self.cors()
            self.end_headers()
            return
        if args.delay_ms:
            time.sleep(args.delay_ms / 1000)
        self.send_response(206 if match else 200)
        self.cors()
        self.send_header("Content-Type", "application/vnd.pmtiles")
        self.send_header("Accept-Ranges", "bytes")
        self.send_header("Cache-Control", "public, max-age=31536000, immutable")
        self.send_header("ETag", etag)
        self.send_header("Content-Length", str(end - start + 1))
        if match:
            self.send_header("Content-Range", f"bytes {start}-{end}/{size}")
        self.end_headers()
        if body:
            try:
                with archive.open("rb") as file:
                    file.seek(start)
                    remaining = end - start + 1
                    while remaining:
                        chunk = file.read(min(remaining, 65536))
                        self.wfile.write(chunk)
                        remaining -= len(chunk)
            except (BrokenPipeError, ConnectionResetError):
                return

    def log_message(self, *_):
        pass


with ThreadingHTTPServer(("127.0.0.1", args.port), RangeHandler) as server:
    print(server.server_port, flush=True)
    server.serve_forever()
