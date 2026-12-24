import type { ExpressionSpecification, LayerSpecification, StyleSpecification } from 'maplibre-gl';
import type { MapTheme } from './map-config';

export const BASEMAP_SOURCE = 'momap-basemap';
export const BASEMAP_ATTRIBUTION = '© <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener noreferrer">OpenStreetMap közreműködők</a> · <a href="https://protomaps.com/" target="_blank" rel="noopener noreferrer">Protomaps</a>';
export const GLYPH_TEMPLATE = '/assets/map-glyphs/{fontstack}/{range}.pbf';
const FONT = 'Noto Sans Regular';

const palettes = {
  light: { land: '#f4f2e9', water: '#a5cddb', green: '#c9dcc1', built: '#e8e1d6', building: '#d3c7b9',
    minor: '#fffefa', major: '#ecc88f', edge: '#c9bfb1', rail: '#8a7f8a', border: '#928779',
    town: '#23312f', street: '#4d514b', halo: '#fffcf2', transit: '#37586e', county: '#587029' },
  dark: { land: '#202924', water: '#294c63', green: '#2c3d31', built: '#2d3331', building: '#3e4740',
    minor: '#596763', major: '#a38560', edge: '#212927', rail: '#a895ab', border: '#9b8e79',
    town: '#f2efe4', street: '#d8d6ca', halo: '#212a24', transit: '#9cc5dc', county: '#c6f05a' },
} satisfies Record<MapTheme, Record<string, string>>;

export const mapPalette = (theme: MapTheme) => palettes[theme];
const source = BASEMAP_SOURCE;
const name: ExpressionSpecification = ['coalesce', ['get', 'name:hu'], ['get', 'name'], ''];

export function baseStyle(theme: MapTheme): StyleSpecification {
  return { version: 8, glyphs: GLYPH_TEMPLATE, sources: {}, layers: [
    { id: 'momap-background', type: 'background', paint: { 'background-color': mapPalette(theme).land } },
  ] };
}

export function basemapLayers(theme: MapTheme): LayerSpecification[] {
  const p = mapPalette(theme);
  return [
    { id: 'base-urban', type: 'fill', source, 'source-layer': 'landuse', minzoom: 7,
      filter: ['match', ['get', 'kind'], ['residential', 'industrial', 'commercial', 'retail'], true, false],
      paint: { 'fill-color': p.built } },
    { id: 'base-green', type: 'fill', source, 'source-layer': 'landcover',
      filter: ['match', ['get', 'kind'], ['forest', 'wood', 'grass', 'grassland', 'scrub', 'park', 'meadow'], true, false],
      paint: { 'fill-color': p.green } },
    { id: 'base-parks', type: 'fill', source, 'source-layer': 'landuse', minzoom: 9,
      filter: ['match', ['get', 'kind'], ['park', 'forest', 'wood', 'grass', 'nature_reserve', 'recreation_ground'], true, false],
      paint: { 'fill-color': p.green } },
    { id: 'base-water', type: 'fill', source, 'source-layer': 'water', filter: ['==', ['geometry-type'], 'Polygon'],
      paint: { 'fill-color': p.water } },
    { id: 'base-streams', type: 'line', source, 'source-layer': 'water', filter: ['==', ['geometry-type'], 'LineString'],
      paint: { 'line-color': p.water, 'line-width': ['interpolate', ['linear'], ['zoom'], 8, 0.6, 16, 3] } },
    { id: 'base-boundaries', type: 'line', source, 'source-layer': 'boundaries',
      filter: ['==', ['get', 'kind'], 'country'], paint: { 'line-color': p.border, 'line-width': 1.1, 'line-dasharray': [3, 2] } },
    { id: 'base-buildings', type: 'fill', source, 'source-layer': 'buildings', minzoom: 13,
      paint: { 'fill-color': p.building, 'fill-opacity': ['interpolate', ['linear'], ['zoom'], 13, 0.35, 16, 0.85] } },
    { id: 'base-road-edge', type: 'line', source, 'source-layer': 'roads', minzoom: 8,
      filter: ['match', ['get', 'kind'], ['highway', 'major_road', 'minor_road'], true, false],
      paint: { 'line-color': p.edge, 'line-width': ['interpolate', ['linear'], ['zoom'], 8, 1, 15, 5, 19, 16] } },
    { id: 'base-road', type: 'line', source, 'source-layer': 'roads',
      filter: ['match', ['get', 'kind'], ['highway', 'major_road', 'minor_road', 'other', 'path'], true, false],
      paint: { 'line-color': ['match', ['get', 'kind'], ['highway', 'major_road'], p.major, p.minor],
        'line-width': ['interpolate', ['linear'], ['zoom'], 5, 0.6, 15, 3.2, 19, 13] } },
    { id: 'base-rail', type: 'line', source, 'source-layer': 'roads', minzoom: 9,
      filter: ['==', ['get', 'kind'], 'rail'], paint: { 'line-color': p.rail, 'line-width': 1.1, 'line-dasharray': [2, 2] } },
    { id: 'base-road-names', type: 'symbol', source, 'source-layer': 'roads', minzoom: 13,
      filter: ['has', 'name'], layout: { 'symbol-placement': 'line', 'text-font': [FONT],
        'text-field': name, 'text-size': 11, 'symbol-spacing': 350 }, paint: { 'text-color': p.street, 'text-halo-color': p.halo, 'text-halo-width': 1.1 } },
    { id: 'base-transit', type: 'symbol', source, 'source-layer': 'pois', minzoom: 14,
      filter: ['match', ['get', 'kind'], ['station', 'bus_station', 'railway_station', 'tram_stop', 'halt', 'ferry_terminal'], true, false],
      layout: { 'text-font': [FONT], 'text-field': name, 'text-size': 10, 'text-max-width': 8 },
      paint: { 'text-color': p.transit, 'text-halo-color': p.halo, 'text-halo-width': 1 } },
    { id: 'base-places', type: 'symbol', source, 'source-layer': 'places', minzoom: 4,
      layout: { 'text-font': [FONT], 'text-field': name, 'text-size': ['interpolate', ['linear'], ['zoom'], 4, 10, 11, 14, 16, 17],
        'text-max-width': 10, 'symbol-sort-key': ['coalesce', ['get', 'rank'], 99] },
      paint: { 'text-color': p.town, 'text-halo-color': p.halo, 'text-halo-width': 1.4 } },
  ];
}

// OpenFreeMap's OpenMapTiles schema is distinct from the Protomaps schema.
export function openFreeMapLayers(theme: MapTheme): LayerSpecification[] {
  const p = mapPalette(theme);
  return [
    { id: 'ofm-landcover', type: 'fill', source, 'source-layer': 'landcover', paint: { 'fill-color': p.green, 'fill-opacity': 0.6 } },
    { id: 'ofm-park', type: 'fill', source, 'source-layer': 'park', paint: { 'fill-color': p.green, 'fill-opacity': 0.75 } },
    { id: 'ofm-water', type: 'fill', source, 'source-layer': 'water', paint: { 'fill-color': p.water } },
    { id: 'ofm-waterway', type: 'line', source, 'source-layer': 'waterway', paint: { 'line-color': p.water, 'line-width': 1.2 } },
    { id: 'ofm-boundary', type: 'line', source, 'source-layer': 'boundary', filter: ['<=', ['get', 'admin_level'], 4],
      paint: { 'line-color': p.border, 'line-width': 1.1, 'line-dasharray': [3, 2] } },
    { id: 'ofm-buildings', type: 'fill', source, 'source-layer': 'building', minzoom: 13, paint: { 'fill-color': p.building } },
    { id: 'ofm-road', type: 'line', source, 'source-layer': 'transportation', filter: ['==', ['geometry-type'], 'LineString'],
      paint: { 'line-color': ['match', ['get', 'class'], ['motorway','trunk','primary','secondary'], p.major, p.minor],
        'line-width': ['interpolate', ['linear'], ['zoom'], 6, 0.5, 14, 2.5, 18, 10] } },
    { id: 'ofm-street-names', type: 'symbol', source, 'source-layer': 'transportation_name', minzoom: 13,
      layout: { 'symbol-placement': 'line', 'text-font': [FONT], 'text-field': name, 'text-size': 11 },
      paint: { 'text-color': p.street, 'text-halo-color': p.halo, 'text-halo-width': 1.1 } },
    { id: 'ofm-places', type: 'symbol', source, 'source-layer': 'place',
      layout: { 'text-font': [FONT], 'text-field': name, 'text-size': ['interpolate', ['linear'], ['zoom'], 4, 10, 11, 14, 16, 17] },
      paint: { 'text-color': p.town, 'text-halo-color': p.halo, 'text-halo-width': 1.4 } },
  ];
}
