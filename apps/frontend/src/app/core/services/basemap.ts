import type { ErrorEvent, Map, MapSourceDataEvent } from 'maplibre-gl';
import { resolveBasemap, type BasemapConfig, type MapTheme } from '../config/map-config';
import { BASEMAP_ATTRIBUTION, BASEMAP_SOURCE, basemapLayers, mapPalette, openFreeMapLayers } from '../config/map-style';
import { acquireArchive } from './archive-protocol';

export type BasemapState = 'geometry' | 'loading' | 'ready' | 'fallback' | 'error';
export const runtimeBasemap = () => resolveBasemap(window.MOMAP_CONFIG?.basemap, window.location.origin);

export class Basemap {
  private archive?: ReturnType<typeof acquireArchive>;
  private disposed = false;
  private current?: BasemapState;
  private theme: MapTheme;
  private active?: 'pmtiles' | 'openfreemap';
  private readonly data = (event: MapSourceDataEvent) => {
    if (event.sourceId === BASEMAP_SOURCE && event.isSourceLoaded && this.active && this.current === 'loading') {
      this.publish(this.active === 'openfreemap' && this.config.provider === 'pmtiles' ? 'fallback' : 'ready');
    }
  };
  private readonly error = (event: ErrorEvent & { sourceId?: string }) => {
    if (event.sourceId !== BASEMAP_SOURCE || !this.active || this.current === 'error') return;
    const failed = this.active;
    this.publish('error');
    queueMicrotask(() => {
      if (this.disposed || this.active !== failed) return;
      this.remove();
      if (failed === 'pmtiles' && this.config.provider === 'pmtiles' && this.config.fallback) this.loadOpenFreeMap();
    });
  };

  constructor(private map: Map, private config: BasemapConfig, private state: (value: BasemapState) => void,
    private before?: string) {
    this.theme = config.theme;
    map.on('sourcedata', this.data);
    map.on('error', this.error);
  }

  private publish(state: BasemapState) {
    if (this.current === state) return;
    this.current = state;
    this.state(state);
  }

  get retryable() { return this.config.provider !== 'geometry'; }

  async load() {
    if (this.disposed) return;
    if (this.active) {
      if (this.current !== 'fallback' && this.current !== 'error') return;
      this.remove();
    }
    if (this.config.provider === 'geometry') {
      this.publish(this.config.invalid ? 'error' : 'geometry');
      return;
    }
    if (this.config.provider === 'openfreemap') {
      this.loadOpenFreeMap();
      return;
    }
    this.active = 'pmtiles';
    const url = this.config.archive;
    this.publish('loading');
    let archive: ReturnType<typeof acquireArchive> | undefined;
    try {
      archive = acquireArchive(url);
      this.archive = archive;
      const h = await archive.header();
      if (this.disposed || this.archive !== archive) return;
      this.map.addSource(BASEMAP_SOURCE, {
        type: 'vector',
        tiles: [`pmtiles://${url}/{z}/{x}/{y}`],
        minzoom: h.minZoom, maxzoom: h.maxZoom, bounds: [h.minLon, h.minLat, h.maxLon, h.maxLat],
        attribution: BASEMAP_ATTRIBUTION,
      });
      for (const layer of basemapLayers(this.theme)) this.map.addLayer(layer, this.before);
    } catch {
      if (this.disposed || this.archive !== archive) return;
      this.remove();
      if (this.config.fallback) this.loadOpenFreeMap();
      else this.publish('error');
    }
  }

  private loadOpenFreeMap() {
    this.active = 'openfreemap';
    this.publish('loading');
    try {
      this.map.addSource(BASEMAP_SOURCE, {
        type: 'vector',
        url: 'https://tiles.openfreemap.org/planet',
        attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap közreműködők</a> · <a href="https://openfreemap.org/">OpenFreeMap</a>',
      });
      for (const layer of openFreeMapLayers(this.theme)) this.map.addLayer(layer, this.before);
    } catch {
      this.remove();
      this.publish('error');
    }
  }

  private layers() {
    return this.active === 'openfreemap' ? openFreeMapLayers(this.theme) : basemapLayers(this.theme);
  }

  setTheme(theme: MapTheme) {
    this.theme = theme;
    this.map.setPaintProperty('momap-background', 'background-color', mapPalette(theme).land);
    for (const layer of this.layers()) {
      if (!this.map.getLayer(layer.id) || !('paint' in layer)) continue;
      for (const [name, value] of Object.entries(layer.paint ?? {})) this.map.setPaintProperty(layer.id, name, value);
    }
  }

  private remove() {
    if (this.map.getSource(BASEMAP_SOURCE)) {
      for (const layer of this.layers()) if (this.map.getLayer(layer.id)) this.map.removeLayer(layer.id);
      this.map.removeSource(BASEMAP_SOURCE);
    }
    this.archive?.release();
    this.archive = undefined;
    this.active = undefined;
  }

  dispose() {
    this.disposed = true;
    this.map.off('sourcedata', this.data);
    this.map.off('error', this.error);
    this.archive?.release();
    this.archive = undefined;
  }
}
