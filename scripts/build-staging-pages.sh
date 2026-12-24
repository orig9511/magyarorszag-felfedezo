#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
case "${1:-}" in
  frontend|admin) app=$1 ;;
  *) printf 'Usage: %s <frontend|admin> [https://api-origin]\n' "$0" >&2; exit 2 ;;
esac
config=$(node scripts/maps/runtime-config.mjs "$app" "${2:-}"   "${MOMAP_BASEMAP_ARCHIVE:-}" "${MOMAP_BASEMAP_THEME:-light}" "${MOMAP_BASEMAP_FALLBACK:-geometry}")
cd "apps/$app"
npm ci
npm run build
printf '%s\n' "$config" > dist/browser/assets/runtime-config.js
test -f dist/browser/_headers && test -f dist/browser/_redirects
printf 'Static artifacts: apps/%s/dist/browser\n' "$app"
