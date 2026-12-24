export type MapTheme = 'light' | 'dark';
export type BasemapConfig =
  | { provider: 'geometry'; theme: MapTheme; invalid?: boolean }
  | { provider: 'openfreemap'; theme: MapTheme }
  | { provider: 'pmtiles'; theme: MapTheme; archive: string; fallback?: 'openfreemap' };

export const TILE_ORIGINS = ['https://tiles.momap.online', 'https://tiles.momap.hu'];
const archivePath = /^\/maps\/[a-z\d][a-z\d-]{0,62}\/[a-f\d]{64}\.pmtiles$/;

/** Runtime choices are data. The application owns the style, glyph template and hosts. */
export function resolveBasemap(value: unknown, site: string): BasemapConfig {
  const config = value && typeof value === 'object' ? value as Record<string, unknown> : {};
  const theme = config['theme'] === 'dark' ? 'dark' : 'light';
  if (!value || config['provider'] === 'geometry') return { provider: 'geometry', theme };
  if (config['provider'] === 'openfreemap') return { provider: 'openfreemap', theme };
  if (config['provider'] === 'pmtiles' && typeof config['archive'] === 'string') {
    try {
      const url = new URL(config['archive'], site);
      const local = new URL(site);
      const loopback = (hostname: string) => ['localhost', '127.0.0.1', '[::1]'].includes(hostname);
      const trustedOrigin = TILE_ORIGINS.includes(url.origin) ||
        (url.protocol === 'https:' && url.origin === local.origin) ||
        (local.protocol === 'http:' && url.protocol === 'http:' && loopback(local.hostname) && loopback(url.hostname));
      if (trustedOrigin && archivePath.test(url.pathname) && !url.search && !url.hash && !url.username && !url.password) {
        return { provider: 'pmtiles', archive: url.href, theme, ...(config['fallback'] === 'openfreemap' ? { fallback: 'openfreemap' as const } : {}) };
      }
    } catch { /* Invalid configuration stays on the offline geometry map. */ }
  }
  return { provider: 'geometry', theme, invalid: true };
}
