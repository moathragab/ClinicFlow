declare global {
  interface Window {
    __CF_CONFIG__?: {
      apiBaseUrl?: string;
    };
  }
}

export function getApiBaseUrl(): string {
  if (typeof window === 'undefined') return '';
  const raw = window.__CF_CONFIG__?.apiBaseUrl?.trim() ?? '';
  return raw.replace(/\/+$/, '');
}

export function resolveApiUrl(path: string): string {
  if (!path.startsWith('/')) return path;
  const base = getApiBaseUrl();
  return base ? `${base}${path}` : path;
}

export function resolveAssetUrl(url: string | null | undefined): string {
  if (!url) return '';
  if (url.startsWith('/')) {
    const base = getApiBaseUrl();
    return base ? `${base}${url}` : url;
  }
  return url;
}
