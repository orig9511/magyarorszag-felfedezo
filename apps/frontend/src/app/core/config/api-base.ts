import type { BasemapConfig } from './map-config';

declare global {
  interface Window {
    MOMAP_CONFIG?: {
      apiBaseUrl?: string;
      basemap?: Pick<BasemapConfig, 'provider' | 'theme'> & { archive?: string; fallback?: 'openfreemap' };
    };
  }
}

export function apiUrl(path: string): string {
  const base = window.MOMAP_CONFIG?.apiBaseUrl?.replace(/\/+$/, '') ?? '';
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  return `${base}${normalizedPath}`;
}
