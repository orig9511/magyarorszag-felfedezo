#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
case "${1:-}" in
  frontend|admin) app=$1 ;;
  *) printf 'Usage: %s <frontend|admin> [https://api-origin]\n' "$0" >&2; exit 2 ;;
esac
export MOMAP_PAGES_API_ORIGIN=${2:-}
config=$(node <<'JS'
const raw = process.env.MOMAP_PAGES_API_ORIGIN;
let apiBaseUrl = '';
if (raw) {
  const url = new URL(raw);
  if (url.protocol !== 'https:' || url.username || url.password || url.pathname !== '/' ||
      url.search || url.hash) {
    throw new Error('Provide an exact HTTPS API origin without credentials, path, query, or fragment.');
  }
  apiBaseUrl = url.origin;
}
process.stdout.write('window.MOMAP_CONFIG = ' + JSON.stringify({ apiBaseUrl }) + ';\n');
JS
)
cd "apps/$app"
npm ci
npm run build
printf '%s\n' "$config" > dist/browser/assets/runtime-config.js
test -f dist/browser/_headers && test -f dist/browser/_redirects
printf 'Static artifacts: apps/%s/dist/browser\n' "$app"
