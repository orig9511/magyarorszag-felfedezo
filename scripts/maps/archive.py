#!/usr/bin/env python3
"""Stage and verify immutable PMTiles artifacts using the pinned upstream CLI."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timezone
import hashlib
import json
import math
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener

CLI_VERSION = "1.31.2"
SCHEMA = "protomaps-v4"
LAYERS = {"boundaries", "buildings", "landcover", "landuse", "places", "pois", "roads", "water"}
ATTRIBUTION = "© OpenStreetMap contributors (ODbL 1.0); Protomaps basemap"
ARCHIVE_LIMIT = 2 * 1024 ** 3


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


http = build_opener(NoRedirect())
http.addheaders = [("User-Agent", "MOMAP-PMTiles-archive-validator/1")]


def require(test, message):
    if not test:
        raise ValueError(message)


def https_url(url):
    parsed = urlsplit(url)
    require(parsed.scheme == "https" and parsed.hostname and not any(
        (parsed.username, parsed.password, parsed.query, parsed.fragment)
    ), "Use an HTTPS URL without embedded credentials or parameters.")
    return url


def bbox(text):
    values = tuple(float(part) for part in text.split(","))
    require(len(values) == 4 and all(math.isfinite(x) for x in values), "Provide four finite bbox coordinates.")
    west, south, east, north = values
    require(-180 <= west < east <= 180 and -85 <= south < north <= 85, "Invalid bbox.")
    return values


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def cli(program, *args, capture=True, timeout=90, max_bytes=None):
    child_limits = None
    if max_bytes is not None:
        import resource

        def child_limits():
            resource.setrlimit(resource.RLIMIT_FSIZE, (max_bytes, max_bytes))

    return subprocess.run([program, *map(str, args)], check=True, timeout=timeout, text=True,
                          stdout=subprocess.PIPE if capture else None, preexec_fn=child_limits).stdout


def pinned_cli(program):
    require(cli(program, "version").startswith(f"pmtiles {CLI_VERSION},"), f"Install PMTiles CLI {CLI_VERSION}.")


def tagged(response):
    tag = response.headers.get("ETag", "")
    require(re.fullmatch(r'"[^"]+"', tag), "Missing strong archive ETag.")
    return tag


def source_tag(url):
    with http.open(Request(url, headers={"Range": "bytes=0-126"}), timeout=20) as response:
        require(response.status == 206 and re.fullmatch(r"bytes 0-126/\d+", response.headers.get("Content-Range", ""))
                and response.read(128).startswith(b"PMTiles\x03"), "The source did not return a PMTiles v3 range.")
        return tagged(response)


def inspect(program, path, bounds, minzoom, maxzoom, max_bytes):
    size = path.stat().st_size
    require(127 < size <= max_bytes, "Archive size exceeds the configured limits.")
    header = json.loads(cli(program, "show", path, "--header-json"))
    metadata = json.loads(cli(program, "show", path, "--metadata"))
    require(header["tile_type"] == "mvt" and header["tile_compression"] in {"gzip", "none"}, "Unsupported tile format.")
    require(str(metadata["version"]).split(".")[0] == "4", "Expected Protomaps basemap schema v4.")
    require(header["minzoom"] == minzoom and header["maxzoom"] == maxzoom, "Archive zooms do not match the reviewed contract.")
    west, south, east, north = bbox(",".join(map(str, header["bounds"])))
    w, s, e, n = bounds
    require(west - 1e-6 <= w and south - 1e-6 <= s and east + 1e-6 >= e and north + 1e-6 >= n,
            "The archive does not cover the requested bbox.")
    require(LAYERS <= {layer["id"] for layer in metadata["vector_layers"]}, "Archive is incompatible with the Protomaps layer contract.")
    cli(program, "verify", path, timeout=900)
    return header, size


def stage(args):
    bounds = bbox(args.bbox)
    require(0 <= args.minzoom <= args.maxzoom <= 16, "Invalid zooms.")
    require(127 < args.max_bytes <= ARCHIVE_LIMIT, "Use a bounded archive size of at most 2 GiB.")
    require(re.fullmatch(r"[a-z0-9][a-z0-9-]{0,62}", args.release), "Invalid release label.")
    require(re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9._-]{0,80}", args.source_version), "Invalid source version.")
    source = https_url(args.source)
    pinned_cli(args.pmtiles)
    tag = source_tag(source)
    require(tag == args.source_etag, "The source ETag differs from the approved version.")
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=True)
    target = root / args.release
    require(not target.exists() and not target.is_symlink(), "Release already exists. Choose a new immutable label.")
    if args.command == "extract":
        command = ["extract", source, "archive.pmtiles", f"--bbox={args.bbox}", f"--minzoom={args.minzoom}",
                   f"--maxzoom={args.maxzoom}", "--download-threads=2"]
        if args.dry_run:
            cli(args.pmtiles, *command, "--dry-run", capture=False, timeout=180)
            return
    require(shutil.disk_usage(root).free >= args.max_bytes + 32 * 1024 ** 2, "Insufficient free disk for the allowed archive size.")
    with tempfile.TemporaryDirectory(prefix=".pmtiles-", dir=root) as temporary:
        temp = Path(temporary)
        bundle = temp / "release"
        bundle.mkdir()
        archive = bundle / "archive.pmtiles"
        if args.command == "extract":
            command[2] = str(archive)
            cli(args.pmtiles, *command, capture=False, timeout=args.timeout, max_bytes=args.max_bytes)
        else:
            require(re.fullmatch(r"[a-f0-9]{64}", args.sha256), "An approved SHA-256 is required for a prepared archive.")
            with http.open(source, timeout=30) as resp, archive.open("xb") as file:
                require(resp.status == 200 and tagged(resp) == tag, "Prepared archive changed before download.")
                require(0 < int(resp.headers.get("Content-Length", "0")) <= args.max_bytes, "Unexpected download size.")
                transferred = 0
                while chunk := resp.read(1024 * 1024):
                    transferred += len(chunk)
                    require(transferred <= args.max_bytes, "Prepared archive exceeded its size limit.")
                    file.write(chunk)
            require(sha(archive) == args.sha256, "Prepared archive checksum mismatch.")
        require(source_tag(source) == tag, "Source changed during acquisition.")
        header, size = inspect(args.pmtiles, archive, bounds, args.minzoom, args.maxzoom, args.max_bytes)
        digest = sha(archive)
        name = f"{digest}.pmtiles"
        archive.rename(bundle / name)
        manifest = {
            "manifestVersion": 1, "schema": SCHEMA, "release": args.release,
            "object": f"maps/{args.release}/{name}", "sha256": digest, "sizeBytes": size,
            "bounds": header["bounds"], "minZoom": args.minzoom, "maxZoom": args.maxzoom,
            "source": {"url": source, "etag": tag, "version": args.source_version, "method": args.command},
            "createdAt": datetime.now(timezone.utc).isoformat(), "tool": f"go-pmtiles {CLI_VERSION}",
            "attribution": ATTRIBUTION, "license": "https://opendatacommons.org/licenses/odbl/1-0/",
            "requestedBbox": bounds,
        }
        (bundle / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
        # A concurrent publisher must never replace a versioned artifact.
        target.mkdir(exist_ok=False)
        try:
            (bundle / name).rename(target / name)
            (bundle / "manifest.json").rename(target / "manifest.json")
        except OSError:
            for file in target.iterdir():
                file.unlink()
            target.rmdir()
            raise
        print(target / "manifest.json")


def validated_manifest(file):
    manifest = json.loads(file.read_text())
    digest = manifest["sha256"]
    release = manifest["release"]
    require(manifest["manifestVersion"] == 1 and manifest["schema"] == SCHEMA, "Unsupported manifest.")
    require(re.fullmatch(r"[a-z0-9][a-z0-9-]{0,62}", release) and re.fullmatch(r"[a-f0-9]{64}", digest)
            and manifest["object"] == f"maps/{release}/{digest}.pmtiles", "Unexpected immutable object path.")
    archive = file.parent / f"{digest}.pmtiles"
    require(archive.is_file() and not archive.is_symlink() and 127 < archive.stat().st_size == manifest["sizeBytes"] <= ARCHIVE_LIMIT,
            "Missing archive or incorrect size.")
    require(sha(archive) == digest, "Local archive checksum mismatch.")
    return manifest, archive


def check_http(args):
    manifest, archive = validated_manifest(args.manifest)
    url = args.origin.rstrip("/") + "/" + manifest["object"]
    parts = urlsplit(url)
    if parts.hostname not in {"localhost", "127.0.0.1", "::1"}:
        https_url(url)
    size = manifest["sizeBytes"]
    with archive.open("rb") as file:
        header = file.read(127)
    ranges = [(0, 126), (127, min(size - 1, 16383)), (size - min(1024, size), size - 1)]
    require(header.startswith(b"PMTiles\x03"), "Local archive is not PMTiles v3.")

    def compare(interval):
        start, end = interval
        with http.open(Request(url, headers={"Range": f"bytes={start}-{end}", "Origin": args.site}), timeout=20) as response:
            require(response.status == 206 and response.headers.get("Accept-Ranges") == "bytes", "Expected HTTP 206 with byte ranges.")
            require(response.headers.get("Content-Range") == f"bytes {start}-{end}/{size}", "Unexpected Content-Range.")
            require(response.headers.get("Access-Control-Allow-Origin") == args.site, "Unexpected allowed origin.")
            require({"etag", "content-range", "accept-ranges"} <= {
                x.strip().lower() for x in (response.headers.get("Access-Control-Expose-Headers") or "").split(",")
            }, "Required headers are not exposed by CORS.")
            require(response.headers.get("Content-Encoding") in {None, "identity"}, "Archive bytes must not be transformed.")
            payload = response.read(end - start + 2)
            tag = tagged(response)
            cache = response.headers.get("CF-Cache-Status", "unreported")
            with archive.open("rb") as file:
                file.seek(start)
                require(len(payload) == end - start + 1 and payload == file.read(len(payload)), "Range bytes differ from the local archive.")
            return tag, cache

    with ThreadPoolExecutor(max_workers=3) as executor:
        results = list(executor.map(compare, ranges))
    require(len({result[0] for result in results}) == 1, "Range ETags do not match.")
    if args.full:
        with http.open(url, timeout=30) as response:
            require(response.status == 200 and tagged(response) == results[0][0], "Archive changed before full validation.")
            digest, received = hashlib.sha256(), 0
            while chunk := response.read(1024 * 1024):
                received += len(chunk)
                require(received <= size, "Remote archive exceeds expected size.")
                digest.update(chunk)
            require(received == size and digest.hexdigest() == manifest["sha256"], "Remote archive SHA-256 mismatch.")
    print("PASS concurrent byte ranges, CORS and ETag. CDN observations:", ", ".join(x[1] for x in results))
    if args.full:
        print("PASS remote archive SHA-256.")


def retention(args):
    require(args.keep >= 2, "Retain at least the active and rollback versions.")
    require(args.active != args.rollback, "Provide two distinct protected release IDs.")
    versions = []
    for candidate in args.output.glob("*/manifest.json"):
        manifest, _ = validated_manifest(candidate)
        versions.append((manifest["createdAt"], manifest["release"], manifest["object"]))
    protected = {args.active, args.rollback}
    require(protected <= {release for _, release, _ in versions}, "Both protected versions must be present in the inventory.")
    for _, release, object_key in sorted(versions, reverse=True):
        if release in protected:
            continue
        if len(protected) < args.keep:
            protected.add(release)
        else:
            print(f"Review deletion of {object_key}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    for name in ("extract", "fetch"):
        cmd = sub.add_parser(name)
        for key in ("source", "source-etag", "source-version", "bbox", "release"):
            cmd.add_argument("--" + key, required=True)
        cmd.add_argument("--output", type=Path, required=True)
        cmd.add_argument("--minzoom", type=int, default=0)
        cmd.add_argument("--maxzoom", type=int, required=True)
        cmd.add_argument("--max-bytes", type=int, required=True)
        cmd.add_argument("--timeout", type=int, default=1800)
        cmd.add_argument("--pmtiles", default="pmtiles")
        if name == "extract":
            cmd.add_argument("--dry-run", action="store_true")
        else:
            cmd.add_argument("--sha256", required=True)
        cmd.set_defaults(func=stage)
    verify = sub.add_parser("verify")
    verify.add_argument("manifest", type=Path)
    verify.set_defaults(func=lambda args: print(validated_manifest(args.manifest)[0]["object"]))
    remote = sub.add_parser("check-http")
    remote.add_argument("manifest", type=Path)
    remote.add_argument("--origin", required=True)
    remote.add_argument("--site", required=True)
    remote.add_argument("--full", action="store_true")
    remote.set_defaults(func=check_http)
    retain = sub.add_parser("retention", help="Print deletion candidates for owner review without deleting anything.")
    retain.add_argument("--output", type=Path, required=True)
    retain.add_argument("--active", required=True)
    retain.add_argument("--rollback", required=True)
    retain.add_argument("--keep", type=int, default=3)
    retain.set_defaults(func=retention)
    args = parser.parse_args()
    args.func(args)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as error:
        raise SystemExit(f"Map artifact validation failed: {error}") from None
