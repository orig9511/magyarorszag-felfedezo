const [app, api, archive = '', theme = 'light', provider = 'geometry'] = process.argv.slice(2);
if (!['frontend', 'admin'].includes(app) || !['light', 'dark'].includes(theme) || !['geometry', 'openfreemap'].includes(provider)) {
  throw new Error('Usage: runtime-config.mjs frontend|admin [API origin] [archive URL] [light|dark] [geometry|openfreemap]');
}
let apiBaseUrl = '';
if (api) {
  const url = new URL(api);
  if (url.protocol !== 'https:' || url.username || url.password || url.pathname !== '/' ||
      url.hash || url.search) throw new Error('Expected an HTTPS API origin without credentials or path.');
  if (app === 'frontend' && !['https://api.momap.online', 'https://api.momap.hu'].includes(url.origin)) {
    throw new Error('API origin is outside the public app Content Security Policy.');
  }
  apiBaseUrl = url.origin;
}
const config = { apiBaseUrl };
if (app === 'frontend') {
  config.basemap = { provider, theme };
  if (archive) {
    const base = 'https://maps.invalid';
    const url = new URL(archive, base);
    const sameOrigin = url.origin === base && archive.startsWith('/maps/');
    if ((!sameOrigin && !['https://tiles.momap.online', 'https://tiles.momap.hu'].includes(url.origin)) ||
        !/^\/maps\/[a-z\d][a-z\d-]{0,62}\/[a-f\d]{64}\.pmtiles$/.test(url.pathname) ||
        url.username || url.password || url.search || url.hash) {
      throw new Error('Expected an approved immutable PMTiles URL.');
    }
    config.basemap = { provider: 'pmtiles', archive: sameOrigin ? url.pathname : url.href, theme, ...(provider === 'openfreemap' ? { fallback: provider } : {}) };
  }
}
process.stdout.write('window.MOMAP_CONFIG = ' + JSON.stringify(config) + ';\n');
