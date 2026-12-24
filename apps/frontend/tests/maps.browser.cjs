const { before, after, test } = require('node:test');
const assert = require('node:assert/strict');
const { chromium } = require('playwright');
const { spawn } = require('node:child_process');
const fs = require('node:fs/promises');
const http = require('node:http');
const path = require('node:path');
const { once } = require('node:events');
const os = require('node:os');

const root = path.resolve(__dirname, '../../..');
const app = path.resolve(__dirname, '../dist/browser');
const manifestPath = process.env.MOMAP_MAP_FIXTURE || path.join(__dirname, 'fixtures/maps/ci-v4/manifest.json');
const artifacts = process.env.MOMAP_MAP_ARTIFACTS;
const realApi = process.env.MOMAP_PRESENTATION_API;
const types = { '.js': 'application/javascript', '.css': 'text/css', '.svg': 'image/svg+xml', '.pbf': 'application/x-protobuf', '.html': 'text/html' };
const processes = [];
const tileOrigins = new Set();
let browser, server, origin, tileOrigin, manifest;

const polygon = (w, s, e, n) => ({ type: 'MultiPolygon', coordinates: [[[[w,s], [e,s], [e,n], [w,n], [w,s]]]] });
const counties = [
  { id: 'budapest', code: 'HU-BU', name: 'Budapest', active: true, displayGeometry: polygon(18.97, 47.435, 19.185, 47.58) },
  { id: 'hajdu', code: 'HU-HB', name: 'Hajdú-Bihar', active: true, displayGeometry: polygon(21.54, 47.48, 21.72, 47.59) },
];
function fixtures(url) {
  if (url.pathname === '/api/v1/counties') return counties;
  const county = counties.find(c => url.pathname === '/api/v1/counties/' + c.id + '/geometry');
  if (county) return { id: county.id, geometry: county.displayGeometry };
  if (url.pathname === '/api/v1/pois/viewport') return { items: [] };
  if (url.pathname === '/api/v1/events/viewport') {
    const many = url.searchParams.get('fixture') === 'many';
    const starts = new Date(Date.now() + 86400000).toISOString();
    return { items: Array.from({ length: many ? 1000 : 1 }, (_, index) => ({
      id: 'fixture-event-' + index, kind: 'event', title: 'Őszi űrnap', category: 'culture',
      startTime: starts, status: 'published', sponsored: false, countyId: 'budapest',
      location: { type: 'Point', coordinates: [19.066 + (index % 25) * 0.00015, 47.51 + Math.floor(index / 25) * 0.00015] },
    })) };
  }
  return null;
}

async function startTiles(options = [], index = manifestPath) {
  const child = spawn('python3', [path.join(root, 'scripts/maps/range-server.py'), index,
    '--port', '0', '--site', origin, ...options], { stdio: ['ignore', 'pipe', 'inherit'] });
  processes.push(child);
  const output = await Promise.race([once(child.stdout, 'data'), once(child, 'exit').then(() => { throw new Error('Range server exited'); })]);
  const address = 'http://127.0.0.1:' + String(output[0]).trim();
  tileOrigins.add(address);
  return address;
}

before(async () => {
  manifest = JSON.parse(await fs.readFile(manifestPath, 'utf8'));
  server = http.createServer(async (req, res) => {
    try {
      const url = new URL(req.url, origin);
      if (realApi && req.headers['x-presentation-real-api'] === '1' && url.pathname.startsWith('/api/v1/')) {
        const upstream = await fetch(new URL(url.pathname + url.search, realApi), { signal: AbortSignal.timeout(12000) });
        res.writeHead(upstream.status, { 'Content-Type': upstream.headers.get('Content-Type') || 'application/json' });
        res.end(await upstream.text());
        return;
      }
      const payload = fixtures(url);
      if (payload) {
        res.writeHead(200, { 'Content-Type': 'application/json' }).end(JSON.stringify(payload));
        return;
      }
      if (url.pathname === '/assets/runtime-config.js') {
        res.writeHead(200, { 'Content-Type': 'application/javascript', 'Cache-Control': 'no-store' }).end(
          'window.MOMAP_CONFIG=' + JSON.stringify({
            basemap: { provider: 'pmtiles', archive: tileOrigin + '/' + manifest.object, theme: 'light' },
          }) + ';');
        return;
      }
      const pathname = url.pathname.includes('.') ? decodeURIComponent(url.pathname) : '/index.html';
      const file = path.resolve(app, '.' + pathname);
      if (!file.startsWith(app + path.sep)) { res.writeHead(404).end(); return; }
      const body = await fs.readFile(file);
      res.setHeader('Content-Type', types[path.extname(file)] || 'application/octet-stream');
      if (pathname === '/index.html') res.setHeader('Content-Security-Policy',
        "default-src 'self'; connect-src 'self' http://127.0.0.1:*; script-src 'self'; style-src 'self' 'unsafe-inline'; worker-src 'self' blob:; img-src 'self' data: blob:; object-src 'none'");
      res.end(body);
    } catch { res.writeHead(404).end(); }
  });
  server.listen(0, '127.0.0.1');
  await once(server, 'listening');
  origin = 'http://127.0.0.1:' + server.address().port;
  tileOrigin = await startTiles();
  browser = await chromium.launch({ executablePath: process.env.MOMAP_CHROMIUM_PATH,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
  if (artifacts) await fs.mkdir(artifacts, { recursive: true });
});

after(async () => {
  await browser?.close();
  for (const child of processes) child.kill();
  server?.close();
});

async function scene(viewport, run) {
  const context = await browser.newContext({ viewport, reducedMotion: 'reduce', locale: 'hu-HU' });
  const errors = [], external = [], ranges = [];
  try {
    const page = await context.newPage();
    page.on('pageerror', error => errors.push(error.message));
    page.on('console', message => { if (message.type() === 'error') errors.push(message.text()); });
    await page.route('**/*', route => {
      const url = new URL(route.request().url());
      if (url.origin === origin || tileOrigins.has(url.origin)) return route.continue();
      external.push(url.origin);
      return route.abort();
    });
    page.on('response', response => {
      if (response.status() === 206) ranges.push(Number(response.headers()['content-length'] || 0));
    });
    try {
      await run({ page, context, ranges, errors });
    } catch (error) {
      console.error(JSON.stringify({
        basemap: await page.locator('.mapwrap').getAttribute('data-basemap', { timeout: 1000 }).catch(() => null),
        ranges: ranges.length, errors, external,
      }));
      if (artifacts) await screenshot(page, 'failure');
      throw error;
    }
    assert.deepEqual(external, [], 'explorer must not request third-party resources');
    assert.deepEqual(errors.filter(x => !x.includes('GL Driver Message')), []);
  } finally { await context.close(); }
}

async function dismissCookies(page) {
  const button = page.getByRole('button', { name: 'Elutasítom' });
  if (await button.isVisible()) await button.click();
}

async function ready(page) {
  await page.locator('[data-basemap="ready"]').waitFor({ timeout: 20000 });
  await page.locator('.maplibregl-ctrl-attrib a', { hasText: 'OpenStreetMap' }).waitFor({ state: 'visible' });
}
async function screenshot(page, name) {
  if (artifacts) {
    await page.screenshot({ path: path.join(artifacts, name + '.png'), animations: 'disabled' });
  }
}

test('desktop overview, county zoom, event interaction and in-place Light/Dark switch', { timeout: 60000 }, async () => {
  await scene({ width: 1440, height: 900 }, async ({ page, context, ranges }) => {
    const cdp = await context.newCDPSession(page);
    await cdp.send('Performance.enable');
    const start = Date.now();
    await page.goto(origin + '/explore');
    await dismissCookies(page);
    await ready(page);
    const overviewMs = Date.now() - start;
    await screenshot(page, 'hungary-light');
    await page.getByRole('button', { name: /Budapest/ }).first().click();
    await page.locator('.mapwrap .momap-pin[aria-label^="Őszi űrnap"]').waitFor({ state: 'visible' });
    const pin = page.locator('.mapwrap .momap-pin[aria-label^="Őszi űrnap"]');
    await pin.click();
    await page.locator('.maplibregl-popup').waitFor();
    const before = await pin.boundingBox();
    const switchStart = Date.now();
    await page.getByRole('button', { name: 'Sötét térkép' }).click();
    await page.getByRole('button', { name: 'Sötét térkép', pressed: true }).waitFor();
    const switchMs = Date.now() - switchStart;
    const after = await pin.boundingBox();
    assert.ok(Math.abs(before.x - after.x) <= 1 && Math.abs(before.y - after.y) <= 1);
    assert.ok(page.url().includes('county=budapest'));
    assert.equal(await page.locator('.maplibregl-canvas').count(), 1);
    assert.equal(await page.locator('.maplibregl-popup').count(), 1);
    await screenshot(page, 'budapest-dark');
    const canvas = await page.locator('.maplibregl-canvas').boundingBox();
    const pos = { x: canvas.x + canvas.width * 0.55, y: canvas.y + canvas.height * 0.55 };
    for (let i = 0; i < 2; i++) {
      await page.mouse.move(pos.x, pos.y);
      await page.mouse.down();
      await page.mouse.move(pos.x + 32, pos.y + 16, { steps: 4 });
      await page.mouse.up();
      await page.getByRole('button', { name: 'Zoom in' }).click();
    }
    await screenshot(page, 'budapest-zoom-dark');
    const metrics = Object.fromEntries((await cdp.send('Performance.getMetrics')).metrics.map(({ name, value }) => [name, value]));
    assert.ok(ranges.length > 0);
    assert.ok(overviewMs < 20000);
    console.log(JSON.stringify({ scenario: 'desktop + navigation', overviewMs, switchMs,
      rangeRequests: ranges.length, rangeBytes: ranges.reduce((a,b) => a+b, 0), heapBytes: metrics.JSHeapUsedSize, taskSeconds: metrics.TaskDuration }));
  });
});

test('mobile Debrecen with delayed range requests and attribution', { timeout: 60000 }, async () => {
  const fast = tileOrigin;
  tileOrigin = await startTiles(['--delay-ms', '150']);
  try {
    await scene({ width: 390, height: 844 }, async ({ page, ranges }) => {
      const start = Date.now();
      await page.goto(origin + '/explore?county=hajdu-bihar');
      await dismissCookies(page);
      await ready(page);
      await screenshot(page, 'debrecen-mobile');
      assert.ok(page.url().includes('county=hajdu-bihar'));
      console.log(JSON.stringify({ scenario: 'mobile + 150ms delays', readyMs: Date.now() - start,
        rangeRequests: ranges.length, rangeBytes: ranges.reduce((a,b) => a+b, 0) }));
    });
  } finally { tileOrigin = fast; }
});

for (const stage of ['archive', 'tile']) test(`${stage} failure shows geometry and retries`, { timeout: 45000 }, async () => {
  await scene({ width: 1080, height: 720 }, async ({ page, errors }) => {
    const url = tileOrigin + '/' + manifest.object;
    const miss = route => stage === 'tile' && route.request().headers().range === 'bytes=0-16383'
      ? route.continue()
      : route.fulfill({ status: 404, headers: { 'Access-Control-Allow-Origin': origin }, body: '' });
    await page.route(url, miss);
    await page.goto(origin + '/explore');
    await dismissCookies(page);
    await page.locator('[data-basemap="error"]').waitFor();
    assert.ok(await page.locator('.maplibregl-canvas').isVisible());
    await page.unroute(url, miss);
    await page.getByRole('button', { name: 'Újrapróbálás' }).click();
    await ready(page);
    for (let i = errors.length - 1; i >= 0; i--) {
      if (errors[i].includes('404')) errors.splice(i, 1); // The deliberate fixture failure.
    }
  });
});

test('large event snapshot clusters markers instead of mounting all native buttons', { timeout: 45000 }, async () => {
  await scene({ width: 1080, height: 720 }, async ({ page }) => {
    await page.route('**/api/v1/events/viewport?*', route => {
      const url = new URL(route.request().url());
      url.searchParams.set('fixture', 'many');
      return route.fulfill({ json: fixtures(url) });
    });
    await page.goto(origin + '/explore?county=budapest');
    await ready(page);
    const buttons = page.locator('.mapwrap .momap-pin, .mapwrap .momap-cluster');
    await buttons.first().waitFor();
    const count = await buttons.count();
    assert.ok(count > 0 && count < 1000);
    console.log(JSON.stringify({ scenario: '1000 synthetic events', nativeButtons: count }));
  });
});

test('changing runtime manifest selects a distinct immutable version on reload', { timeout: 50000 }, async () => {
  const firstOrigin = tileOrigin, firstManifest = manifest;
  const directory = await fs.mkdtemp(path.join(os.tmpdir(), 'momap-archive-version-'));
  try {
    const index = path.join(directory, 'manifest.json');
    const name = manifest.sha256 + '.pmtiles';
    await fs.symlink(path.join(path.dirname(manifestPath), name), path.join(directory, name));
    const next = { ...manifest, release: 'next-fixture', object: 'maps/next-fixture/' + name };
    await fs.writeFile(index, JSON.stringify(next));
    const second = await startTiles([], index);
    await scene({ width: 900, height: 750 }, async ({ page }) => {
      await page.goto(origin + '/explore');
      await ready(page);
      tileOrigin = second;
      manifest = next;
      const request = page.waitForResponse(response => response.url() === second + '/' + next.object && response.status() === 206);
      await page.reload();
      await request;
      await ready(page);
      assert.equal(await page.locator('.maplibregl-canvas').count(), 1);
    });
  } finally {
    tileOrigin = firstOrigin;
    manifest = firstManifest;
    await fs.rm(directory, { recursive: true, force: true });
  }
});

test('county outage allows free pan, zoom and retry', { timeout: 45000 }, async () => {
  await scene({ width: 1200, height: 850 }, async ({ page }) => {
    const countyUrl = '**/api/v1/counties';
    await page.route(countyUrl, route => route.fulfill({
      status: 200, contentType: 'text/html', body: '<html>Maintenance</html>',
    }));
    await page.goto(origin + '/explore');
    await page.getByText('A vármegyehatárok nem tölthetők be.').first().waitFor();
    const canvas = page.locator('.maplibregl-canvas');
    const box = await canvas.boundingBox();
    assert.ok(box);
    const x = box.x + box.width * .55, y = box.y + box.height * .6;
    await page.mouse.move(x, y);
    await page.mouse.down();
    await page.mouse.move(x + 70, y + 40, { steps: 5 });
    await page.mouse.up();
    const zoom = page.locator('.maplibregl-ctrl-zoom-in');
    assert.equal(await zoom.isEnabled(), true);
    for (let i = 0; i < 5; i++) await zoom.click();
    await page.getByRole('group', {name: 'Találat típusa'}).waitFor();
    await page.unroute(countyUrl);
    await page.getByRole('button', {name: 'Vármegyék újratöltése'}).click();
    await page.getByText('A vármegyehatárok nem tölthetők be.').first().waitFor({state: 'hidden'});
    const countySearch = page.locator('#county-search');
    await countySearch.fill('hajdu-bihar');
    await countySearch.press('Enter');
    await page.getByRole('heading', {name: 'Hajdú-Bihar', exact: true}).waitFor();
  });
});

test('public landing, cities, POI search, filter and details with real PostGIS data',
  { timeout: 90000, skip: realApi ? false : 'MOMAP_PRESENTATION_API requires the imported disposable PostGIS pilot' }, async () => {
    for (const viewport of [{ width: 1360, height: 950 }, { width: 393, height: 852 }]) {
      await scene(viewport, async ({ page }) => {
        await page.route('**/api/v1/**', route => route.continue({
          headers: { ...route.request().headers(), 'x-presentation-real-api': '1' },
        }));
        await page.goto(origin + '/');
        await dismissCookies(page);
        await page.locator('app-county-art svg path').first().waitFor();
        assert.equal(await page.locator('app-county-art svg path').count(), 20);
        await page.locator('.hero-copy').getByRole('link', {name: 'Budapest', exact: true}).click();
        await page.locator('.maplibregl-canvas').waitFor();
        if (viewport.width < 900) await page.getByRole('button', {name: 'Találatok és szűrők'}).click();
        const museum = page.getByRole('searchbox', {name: 'Keresés a látható találatokban'});
        await museum.waitFor();
        await museum.fill('muzeum');
        const result = page.locator('.poi-list .poi-btn').first();
        await result.waitFor();
        assert.match((await result.textContent()).normalize('NFD').replace(/\p{M}/gu, '').toLowerCase(), /muzeum/);
        await museum.fill('múzeum');
        await result.waitFor();
        await page.getByRole('button', {name: 'Látnivalók', exact: true}).click();
        await result.waitFor();
        await result.click();
        if (viewport.width < 900) await page.getByRole('button', {name: 'Találatok és szűrők'}).click();
        await page.getByRole('region', {name: 'Találat részletei'}).getByText(/OpenStreetMap contributors/).waitFor();
        await screenshot(page, viewport.width < 900 ? 'presentation-budapest-mobile' : 'presentation-budapest-desktop');
        const search = page.locator('#county-search');
        await search.fill('Debrecen');
        await search.press('Enter');
        await page.waitForURL(/city=debrecen/);
        if (viewport.width < 900) await page.getByRole('button', {name: 'Találatok és szűrők'}).click();
        await page.getByRole('button', {name: 'Szűrők törlése'}).click();
        await page.locator('.poi-list .poi-btn').first().waitFor();
        if (viewport.width < 900) await page.getByRole('button', {name: 'Térkép', exact: true}).click();
        await page.locator('.mapwrap .momap-pin, .mapwrap .momap-cluster').first().waitFor({ state: 'visible' });
        await screenshot(page, viewport.width < 900 ? 'presentation-debrecen-mobile' : 'presentation-debrecen-desktop');
      });
    }
  });
