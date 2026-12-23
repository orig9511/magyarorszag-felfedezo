import { addProtocol } from 'maplibre-gl';
import { Compression, EtagMismatch, PMTiles, SharedPromiseCache, TileType, type RangeResponse, type Source } from 'pmtiles';

const MAX_RANGE = 2 * 1024 * 1024;
const MAX_ARCHIVE = 2 * 1024 * 1024 * 1024;
const MAX_DECOMPRESSED = 8 * 1024 * 1024;
const active = new Map<string, { archive: PMTiles; controller: AbortController; users: number }>();
let registered = false;

export async function decompressRange(data: ArrayBuffer, compression: Compression): Promise<ArrayBuffer> {
  if (compression === Compression.None) return data;
  if (compression !== Compression.Gzip) throw new Error('Unsupported PMTiles compression mode.');
  const reader = new Blob([data]).stream().pipeThrough(new DecompressionStream('gzip')).getReader();
  const blocks: Uint8Array[] = [];
  let length = 0;
  try {
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      length += value.length;
      if (length > MAX_DECOMPRESSED) throw new Error('PMTiles decompressed data exceeds its limit.');
      blocks.push(value);
    }
  } finally {
    await reader.cancel().catch(() => undefined);
    reader.releaseLock();
  }
  const output = new Uint8Array(length);
  let offset = 0;
  for (const block of blocks) {
    output.set(block, offset);
    offset += block.length;
  }
  return output.buffer;
}

export class ArchiveSource implements Source {
  constructor(private url: string, private lifetime: AbortSignal) {}
  getKey() { return this.url; }

  async getBytes(offset: number, length: number, signal?: AbortSignal, etag?: string): Promise<RangeResponse> {
    if (!Number.isSafeInteger(offset) || !Number.isSafeInteger(length) || offset < 0 ||
        length < 1 || length > MAX_RANGE || offset + length > MAX_ARCHIVE) {
      throw new Error('PMTiles range exceeds its limits.');
    }
    const signals = signal ? [signal, this.lifetime] : [this.lifetime];
    const response = await fetch(this.url, {
      headers: { Range: `bytes=${offset}-${offset + length - 1}` },
      credentials: 'omit', redirect: 'error', signal: AbortSignal.any([...signals, AbortSignal.timeout(12000)]),
    });
    const range = /^bytes (\d+)-(\d+)\/(\d+)$/.exec(response.headers.get('Content-Range') ?? '');
    const nextTag = response.headers.get('ETag') ?? '';
    const [start, end, size] = range ? range.slice(1).map(Number) : [NaN, NaN, NaN];
    const expected = Math.min(offset + length, size) - offset;
    if (response.status !== 206 || start !== offset || end !== offset + expected - 1 ||
        !Number.isSafeInteger(size) || size > MAX_ARCHIVE || expected < 1 || !/^"[^"]+"$/.test(nextTag) || !response.body) {
      await response.body?.cancel();
      throw new Error('The map host did not return a valid partial response.');
    }
    if (etag && etag !== nextTag) {
      await response.body.cancel();
      throw new EtagMismatch('The archive changed during reading.');
    }
    const reader = response.body.getReader();
    const data = new Uint8Array(expected);
    let at = 0;
    try {
      for (;;) {
        const { done, value } = await reader.read();
        if (done) break;
        if (at + value.length > expected) throw new Error('PMTiles response exceeded its declared range.');
        data.set(value, at);
        at += value.length;
      }
    } finally {
      await reader.cancel().catch(() => undefined);
      reader.releaseLock();
    }
    if (at !== expected) throw new Error('PMTiles response was incomplete.');
    return { data: data.buffer, etag: nextTag, cacheControl: response.headers.get('Cache-Control') ?? undefined };
  }
}

export function acquireArchive(url: string) {
  if (!registered) {
    addProtocol('pmtiles', async (request, controller) => {
      const match = /^pmtiles:\/\/(.+\.pmtiles)\/(\d{1,2})\/(\d{1,6})\/(\d{1,6})$/.exec(request.url);
      const entry = match && active.get(match[1]);
      if (!entry || !match) throw new Error('Unregistered PMTiles archive.');
      const [z, x, y] = match.slice(2).map(Number);
      if (z > 20 || x >= 2 ** z || y >= 2 ** z) throw new Error('Invalid map tile.');
      const tile = await entry.archive.getZxy(z, x, y, controller.signal);
      controller.signal.throwIfAborted();
      return { data: tile ? new Uint8Array(tile.data) : new Uint8Array(), cacheControl: tile?.cacheControl };
    });
    registered = true;
  }
  const controller = new AbortController();
  const entry = active.get(url) ?? {
    archive: new PMTiles(new ArchiveSource(url, controller.signal), new SharedPromiseCache(64, true, decompressRange), decompressRange),
    controller, users: 0,
  };
  active.set(url, entry);
  entry.users++;
  let released = false;
  return {
    async header() {
      const header = await entry.archive.getHeader();
      const bounds = [header.minLon, header.minLat, header.maxLon, header.maxLat];
      if (header.specVersion !== 3 || header.tileType !== TileType.Mvt || header.minZoom > header.maxZoom ||
          header.maxZoom > 16 || bounds.some(number => !Number.isFinite(number)) ||
          header.minLon < -180 || header.maxLon > 180 || header.minLat < -86 || header.maxLat > 86 ||
          header.minLon >= header.maxLon || header.minLat >= header.maxLat) {
        throw new Error('Unsupported PMTiles archive metadata.');
      }
      return header;
    },
    release() {
      if (released) return;
      released = true;
      if (--entry.users === 0) {
        entry.controller.abort();
        active.delete(url);
      }
    },
  };
}
