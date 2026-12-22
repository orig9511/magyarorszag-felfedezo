const assert = require('node:assert/strict');
const { readFile } = require('node:fs/promises');
const { createServer } = require('node:http');
const { extname, resolve, sep } = require('node:path');
const { once } = require('node:events');
const { test } = require('node:test');
const { chromium } = require('playwright');

const dist = resolve(__dirname, '../dist/browser');
const types = { '.js': 'application/javascript', '.css': 'text/css', '.html': 'text/html' };

test('standalone admin isolates fixture operations from protected routes', async () => {
  const server = createServer(async (request, response) => {
    const path = new URL(request.url, 'http://localhost').pathname;
    const asset = resolve(dist, '.' + path);
    if (!asset.startsWith(dist + sep) && asset !== dist || path.startsWith('/api/')) {
      response.writeHead(404).end();
      return;
    }
    const file = extname(asset) ? asset : resolve(dist, 'index.html');
    try {
      const content = await readFile(file);
      response.writeHead(200, { 'Content-Type': types[extname(file)] ?? 'application/octet-stream' });
      response.end(content);
    } catch {
      response.writeHead(404).end();
    }
  });
  server.listen(0, '127.0.0.1');
  await once(server, 'listening');
  let browser;
  try {
    browser = await chromium.launch({ executablePath: process.env.MOMAP_CHROMIUM_PATH });
    const origin = 'http://127.0.0.1:' + server.address().port;
    for (const width of [1280, 390]) {
      const page = await browser.newPage({ viewport: { width, height: 900 } });
      const attemptedCalls = [];
      await page.route('**/*', route => {
        const url = new URL(route.request().url());
        if (url.origin !== origin || url.pathname.startsWith('/api/')) {
          attemptedCalls.push(url.pathname);
          return route.fulfill({ status: 404 });
        }
        return route.continue();
      });

      await page.goto(origin + '/fixtures');
      await page.getByRole('status').filter({ hasText: 'kizárólag fixture adatok' }).waitFor();
      assert.equal(await page.getByRole('button', { name: 'Forrásjelölt rögzítése' }).isDisabled(), true);
      await page.getByRole('button', { name: 'AI feladatok és költség' }).click();
      await page.getByText('€0', { exact: true }).nth(1).waitFor();
      assert.equal(await page.getByRole('button', { name: 'Batch export' }).isDisabled(), true);
      await page.getByRole('button', { name: 'Moderáció és pillanatkép' }).click();
      await page.getByRole('heading', { name: 'Nyilvános snapshot' }).waitFor();
      assert.equal(await page.getByRole('button', { name: 'Döntés rögzítése' }).first().isDisabled(), true);
      assert.deepEqual(attemptedCalls, []);

      await page.goto(origin + '/sources');
      await page.waitForURL(origin + '/login');
      assert.deepEqual(attemptedCalls, ['/api/admin/session']);
      await page.getByRole('link', { name: 'Bemutató megnyitása mintaadatokkal' }).click();
      await page.waitForURL(origin + '/fixtures');
      assert.deepEqual(attemptedCalls, ['/api/admin/session']);
      await page.close();
    }
  } finally {
    await browser?.close();
    await new Promise(resolve => server.close(resolve));
  }
});
