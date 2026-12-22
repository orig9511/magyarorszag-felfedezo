declare global {
  interface Window {
    MOMAP_CONFIG?: {
      apiBaseUrl?: string;
    };
  }
}

export function adminApiUrl(path: string): string {
  const base = window.MOMAP_CONFIG?.apiBaseUrl?.replace(/\/+$/, '') ?? '';
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  return `${base}${normalizedPath}`;
}
