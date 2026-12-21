import type { StyleSpecification } from 'maplibre-gl';

/** Configured external style; remote reachability and tile delivery remain unverified. */
export const MAP_STYLE = 'https://tiles.openfreemap.org/styles/liberty';

export const FALLBACK_MAP_STYLE: StyleSpecification = {
  version: 8,
  sources: {},
  layers: [
    {
      id: 'background',
      type: 'background',
      paint: { 'background-color': '#1a241e' },
    },
  ],
};
