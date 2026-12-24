const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const ts = require('typescript');
const pmtiles = require('pmtiles');

function fromTs(file, mocks = {}) {
  const script = ts.transpileModule(fs.readFileSync(path.resolve(__dirname, '../src/app/core', file), 'utf8'),
    { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText;
  const exports = {};
  vm.runInNewContext(script, {
    exports, require: name => mocks[name] ?? require(name), URL, AbortSignal, AbortController,
    Uint8Array, Blob, DecompressionStream, Number, fetch: (...args) => global.fetch(...args), queueMicrotask,
  });
  return exports;
}

const { resolveBasemap } = fromTs('config/map-config.ts');
const { basemapLayers, baseStyle, BASEMAP_SOURCE } = fromTs('config/map-style.ts');
const file = '/maps/release/' + 'a'.repeat(64) + '.pmtiles';
const site = 'https://momap.online';
const json = value => JSON.parse(JSON.stringify(value));

test('runtime defaults to local geometry and accepts only constrained immutable archive URLs', () => {
  assert.deepEqual(json(resolveBasemap(undefined, site)), { provider: 'geometry', theme: 'light' });
  assert.equal(resolveBasemap({ provider: 'pmtiles', archive: 'https://tiles.momap.online' + file }, site).provider, 'pmtiles');
  assert.equal(resolveBasemap({ provider: 'pmtiles', archive: file, theme: 'dark' }, site).theme, 'dark');
  assert.equal(resolveBasemap({ provider: 'pmtiles', archive: 'http://localhost:4174' + file }, 'http://127.0.0.1:4173').provider, 'pmtiles');
  for (const archive of ['https://untrusted.example' + file, 'http://localhost:4174' + file, file + '?token=x',
    file + '#data', '/maps/current.pmtiles', 'https://user:pass@tiles.momap.hu' + file, 'javascript:1']) {
    assert.equal(resolveBasemap({ provider: 'pmtiles', archive }, site).invalid, true);
  }
  assert.equal(resolveBasemap({ provider: 'external' }, site).invalid, true);
});

test('OpenFreeMap can be selected explicitly or as the constrained archive fallback', () => {
  const local = 'https://momap.online';
  const archive = 'https://tiles.momap.online/maps/reviewed/' + 'a'.repeat(64) + '.pmtiles';
  assert.deepEqual(json(resolveBasemap({ provider: 'openfreemap', theme: 'dark' }, local)),
    { provider: 'openfreemap', theme: 'dark' });
  assert.equal(resolveBasemap({ provider: 'pmtiles', archive, fallback: 'openfreemap' }, local).fallback, 'openfreemap');
  assert.equal(resolveBasemap({ provider: 'pmtiles', archive, fallback: 'arbitrary-host' }, local).fallback, undefined);
});

test('both themes share stable layered geometry, local glyphs and Hungarian names', () => {
  const light = basemapLayers('light'), dark = basemapLayers('dark');
  assert.deepEqual(json(light.map(x => x.id)), json(dark.map(x => x.id)));
  assert.equal(new Set(light.map(x => x.id)).size, light.length);
  assert.ok(light.every(layer => layer.source === BASEMAP_SOURCE));
  assert.ok(light.some(layer => layer['source-layer'] === 'buildings'));
  assert.ok(light.some(layer => layer['source-layer'] === 'water'));
  assert.match(JSON.stringify(light), /name:hu/);
  assert.match(baseStyle('light').glyphs, /^\/assets\//);
  assert.notDeepEqual(json(light.map(x => x.paint)), json(dark.map(x => x.paint)));
});

test('range requests are credential-free and fail closed on malformed responses', async () => {
  const { ArchiveSource } = fromTs('services/archive-protocol.ts', { 'maplibre-gl': { addProtocol() {} } });
  const source = new ArchiveSource(site + file, new AbortController().signal);
  const old = global.fetch;
  try {
    global.fetch = async (_, options) => {
      assert.equal(options.credentials, 'omit');
      assert.equal(options.redirect, 'error');
      assert.equal(options.headers.Range, 'bytes=0-4');
      return new Response(new Uint8Array([1, 2, 3]), {
        status: 206, headers: { 'Content-Range': 'bytes 0-2/3', ETag: '"v1"' },
      });
    };
    assert.deepEqual([...new Uint8Array((await source.getBytes(0, 5)).data)], [1, 2, 3]);
    await assert.rejects(() => source.getBytes(0, 5, undefined, '"v2"'), pmtiles.EtagMismatch);
    await assert.rejects(() => source.getBytes(0, 4_000_000), /exceeds/);
    global.fetch = async () => new Response(new Uint8Array([1]), { status: 200 });
    await assert.rejects(() => source.getBytes(0, 5), /partial response/);
    global.fetch = async () => new Response(new Uint8Array([1, 2, 3, 4]), {
      status: 206, headers: { 'Content-Range': 'bytes 0-2/3', ETag: '"v1"' },
    });
    await assert.rejects(() => source.getBytes(0, 5), /exceeded/);
  } finally { global.fetch = old; }
});

test('protocol registers once and rejects any archive without an active lease', async () => {
  let registrations = 0, handler;
  const { acquireArchive } = fromTs('services/archive-protocol.ts', {
    'maplibre-gl': { addProtocol(_, callback) { registrations++; handler = callback; } },
  });
  const first = acquireArchive(site + file), second = acquireArchive(site + file);
  assert.equal(registrations, 1);
  first.release();
  first.release();
  second.release();
  await assert.rejects(() => handler({ url: 'pmtiles://' + site + file + '/0/0/0' }, new AbortController()), /Unregistered/);
});

test('gzip decoding refuses archives whose tile or directory expands past the bound', async () => {
  const { decompressRange } = fromTs('services/archive-protocol.ts', { 'maplibre-gl': { addProtocol() {} } });
  const { gzipSync } = require('node:zlib');
  const ordinary = new Uint8Array(gzipSync('ŐŰ őű'));
  assert.equal(Buffer.from(await decompressRange(ordinary.buffer, pmtiles.Compression.Gzip)).toString(), 'ŐŰ őű');
  const dense = new Uint8Array(gzipSync(Buffer.alloc(9 * 1024 * 1024)));
  await assert.rejects(() => decompressRange(dense.buffer, pmtiles.Compression.Gzip), /exceeds its limit/);
});
