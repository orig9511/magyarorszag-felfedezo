import { Injectable } from '@angular/core';
import { BehaviorSubject, Subject } from 'rxjs';
import maplibregl, { GeoJSONSource, LngLatBounds } from 'maplibre-gl';
import type { Feature, FeatureCollection, Geometry } from 'geojson';
import { CountySummary } from './county.service';
import { MapPins } from './map-pins';
import { buildCountryMask } from './country-mask';
import type { MapTheme } from '../config/map-config';
import { BASEMAP_SOURCE, baseStyle, mapPalette } from '../config/map-style';
import { Basemap, runtimeBasemap, type BasemapState } from './basemap';
import { HUNGARY_EXTENT, MapMode, MapPlace, SearchBounds, hasMapLocation, placeKey } from './discovery.model';

export interface ViewportBounds extends SearchBounds {}
type LooseGeometry = { type: string; coordinates?: unknown };

@Injectable({ providedIn: 'root' })
export class MapService {
  private map: maplibregl.Map | null = null;
  private loaded = false;
  private basemap?: Basemap;
  private pins?: MapPins;
  private resizeObserver?: ResizeObserver;
  private transitionEnd?: () => void;
  private pendingCounty?: { id: string; geometry: LooseGeometry };
  private readonly viewportSubject = new Subject<ViewportBounds>();
  private readonly statusSubject = new BehaviorSubject<string>('initializing');
  private readonly themeSubject = new BehaviorSubject<MapTheme>('light');
  private readonly basemapSubject = new BehaviorSubject<BasemapState>('geometry');
  private readonly modeSubject = new BehaviorSubject<MapMode>('overview');
  private readonly countyClickSubject = new Subject<string>();
  private readonly placeClickSubject = new Subject<string>();
  private readonly detailsSubject = new Subject<string>();
  private readonly popupClosedSubject = new Subject<void>();
  readonly placeDetails$ = this.detailsSubject.asObservable();
  readonly popupClosed$ = this.popupClosedSubject.asObservable();
  readonly viewportChange$ = this.viewportSubject.asObservable();
  readonly status$ = this.statusSubject.asObservable();
  readonly theme$ = this.themeSubject.asObservable();
  readonly basemap$ = this.basemapSubject.asObservable();
  readonly mode$ = this.modeSubject.asObservable();
  readonly countyClick$ = this.countyClickSubject.asObservable();
  readonly placeClick$ = this.placeClickSubject.asObservable();
  private counties: CountySummary[] = [];
  private places: MapPlace[] = [];
  private placesSignature = '';

  initializeMap(container: HTMLElement, _center?: [number, number], _zoom?: number) {
    if (this.map) return;
    this.modeSubject.next('overview');
    this.statusSubject.next('initializing');
    try {
      const config = runtimeBasemap();
      this.themeSubject.next(config.theme);
      this.map = new maplibregl.Map({ container, style: baseStyle(config.theme), center: [19.5, 47.2], zoom: 6,
        maxTileCacheSize: 128, attributionControl: { compact: false },
        renderWorldCopies: false, dragPan: false, scrollZoom: false, boxZoom: false,
        dragRotate: false, keyboard: false, doubleClickZoom: false, touchZoomRotate: false, touchPitch: false });
      this.map.addControl(new maplibregl.NavigationControl({ showCompass: false }), 'bottom-right');
      this.lockNavigation(true);
      this.map.fitBounds(HUNGARY_EXTENT, { padding: 34, duration: 0 });
      // Geometry and MOMAP features are usable before any basemap request completes.
      this.map.on('style.load', () => {
        if (this.loaded) return;
        this.loaded = true;
        this.setupLayers();
        this.syncCounties();
        this.syncPlaces();
        this.statusSubject.next('ready');
        if (this.pendingCounty) this.focusCounty();
        this.basemap = new Basemap(this.map!, config, state => {
          this.basemapSubject.next(state);
          this.map?.setPaintProperty('country-mask', 'fill-opacity', state === 'ready' ? 0.24 : 0.72);
        }, 'country-mask');
        this.basemap.setTheme(this.themeSubject.value);
        void this.basemap.load();
      });
      this.map.on('movestart', () => { if (this.modeSubject.value === 'roam') this.statusSubject.next('moving'); });
      this.map.on('moveend', () => { this.statusSubject.next('ready'); this.emitViewport(); });
      this.map.on('error', (e) => {
        const source = (e as typeof e & { sourceId?: string }).sourceId;
        if (source !== BASEMAP_SOURCE) this.statusSubject.next('map error: A térkép egy eleme nem tölthető be.');
      });
      this.resizeObserver = new ResizeObserver(() => {
        if (!this.map || container.clientWidth === 0 || container.clientHeight === 0) return;
        this.map.resize();
        if (this.modeSubject.value === 'overview') this.map.fitBounds(HUNGARY_EXTENT, { padding: 34, duration: 0 });
      });
      this.resizeObserver.observe(container);
    } catch {
      this.destroy();
      this.statusSubject.next('map error: A térkép nem indítható el.');
    }
  }

  get canRetryBasemap() { return this.basemap?.retryable ?? false; }
  retryBasemap() { void this.basemap?.load(); }
  setTheme(theme: MapTheme) {
    this.themeSubject.next(theme);
    if (!this.map || !this.loaded) return;
    this.basemap?.setTheme(theme);
    this.map.setPaintProperty('county-detail', 'line-color', mapPalette(theme).county);
  }

  setCounties(counties: CountySummary[]) { this.counties = counties; this.syncCounties(); }
  setPlaces(places: MapPlace[]) {
    const signature = JSON.stringify(places.map(p => [placeKey(p), p.location, p.title, p.category]));
    if (signature === this.placesSignature) return;
    this.placesSignature = signature;
    this.places = places;
    this.syncPlaces();
  }
  showCountyDetail(id: string, geometry: LooseGeometry) {
    this.pendingCounty = { id, geometry };
    if (this.loaded) this.focusCounty();
  }
  clearCountyDetail() {
    this.pendingCounty = undefined;
    this.source('county-detail')?.setData({ type: 'FeatureCollection', features: [] });
  }
  resetView() {
    if (!this.map) return;
    this.cancelTransition();
    this.clearCountyDetail();
    this.modeSubject.next('overview');
    this.lockNavigation(true);
    this.setPlaces([]);
    this.map.fitBounds(HUNGARY_EXTENT, { padding: 34, duration: this.duration() });
  }
  selectPlace(key: string | null) { this.pins?.selectPlace(key); }
  highlightPlace(key: string | null) { this.pins?.highlightPlace(key); }
  flyTo(lng: number, lat: number, zoom: number) {
    if (this.modeSubject.value === 'roam') this.map?.flyTo({ center: [lng, lat], zoom, duration: this.duration() });
  }
  destroy() {
    this.cancelTransition(); this.resizeObserver?.disconnect(); this.resizeObserver = undefined;
    this.pins?.destroy(); this.pins = undefined;
    this.basemap?.dispose(); this.basemap = undefined;
    this.map?.remove(); this.map = null; this.loaded = false;
    this.pendingCounty = undefined; this.basemapSubject.next('geometry');
    this.places = []; this.placesSignature = ''; this.counties = []; this.modeSubject.next('overview'); this.statusSubject.next('destroyed');
  }
  private duration() { return window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 0 : 550; }
  private source(id: string) { return this.map?.getSource(id) as GeoJSONSource | undefined; }
  private lockNavigation(locked: boolean) {
    const m = this.map; if (!m) return;
    for (const handler of [m.dragPan, m.scrollZoom, m.boxZoom, m.keyboard, m.doubleClickZoom, m.touchZoomRotate]) {
      if (locked) handler.disable(); else handler.enable();
    }
    // Keep a north-up 2D map in both modes.
    m.dragRotate.disable(); m.touchZoomRotate.disableRotation(); m.touchPitch.disable();
    m.getContainer().querySelectorAll<HTMLButtonElement>('.maplibregl-ctrl-zoom-in, .maplibregl-ctrl-zoom-out')
      .forEach((button) => { button.disabled = locked; button.setAttribute('aria-disabled', String(locked)); });
  }
  private cancelTransition() {
    if (this.transitionEnd) this.map?.off('moveend', this.transitionEnd);
    this.transitionEnd = undefined;
    this.map?.stop();
  }
  private focusCounty() {
    const county = this.pendingCounty, m = this.map;
    if (!county || !m) return;
    const bounds = this.geometryBounds(county.geometry); if (!bounds) return;
    this.cancelTransition();
    this.modeSubject.next('transition'); this.lockNavigation(true);
    this.source('county-detail')?.setData({ type: 'FeatureCollection', features: [
      { type: 'Feature', geometry: county.geometry as Geometry, properties: { id: county.id } },
    ] });
    const complete = () => {
      if (this.transitionEnd !== complete) return;
      m.off('moveend', complete); this.transitionEnd = undefined;
      this.modeSubject.next('roam'); this.lockNavigation(false); this.emitViewport();
    };
    this.transitionEnd = complete;
    m.on('moveend', complete);
    m.fitBounds(bounds, { padding: 42, duration: this.duration() });
    // A no-op fit can have no movement, including reduced-motion selection at identical bounds.
    if (!m.isMoving()) complete();
  }
  private emitViewport() {
    if (!this.map || this.modeSubject.value !== 'roam') return;
    const b = this.map.getBounds();
    this.viewportSubject.next({ minLat: b.getSouth(), maxLat: b.getNorth(), minLng: b.getWest(), maxLng: b.getEast(), zoom: this.map.getZoom() });
  }
  private setupLayers() {
    const m = this.map!;
    const empty: FeatureCollection = { type: 'FeatureCollection', features: [] };
    m.addSource('country-mask', { type: 'geojson', data: empty });
    m.addLayer({ id: 'country-mask', type: 'fill', source: 'country-mask', paint: { 'fill-color': '#070b09', 'fill-opacity': 0.72 } });
    m.addSource('counties', { type: 'geojson', data: empty });
    m.addLayer({ id: 'counties-fill', type: 'fill', source: 'counties', paint: {
      'fill-color': ['case', ['==', ['get', 'active'], true], '#c6f05a', '#6a756c'], 'fill-opacity': 0.09,
      'fill-outline-color': '#9cae83', } });
    m.addLayer({ id: 'county-hover', type: 'line', source: 'counties', filter: ['==', ['get', 'id'], ''], paint: { 'line-color': '#e6ffac', 'line-width': 3 } });
    m.addSource('county-detail', { type: 'geojson', data: empty });
    m.addLayer({ id: 'county-detail', type: 'line', source: 'county-detail', paint: { 'line-color': mapPalette(this.themeSubject.value).county, 'line-width': 2.5 } });
    m.addSource('places', { type: 'geojson', data: empty, cluster: true, clusterMaxZoom: 18, clusterRadius: 45, promoteId: 'key' });
    // The worker still clusters/tiles the source; only visible source features get native pin buttons.
    m.addLayer({ id: 'places', type: 'circle', source: 'places', paint: { 'circle-radius': 1, 'circle-opacity': 0 } });
    this.pins = new MapPins(m, key => this.placeClickSubject.next(key), key => this.detailsSubject.next(key), () => this.popupClosedSubject.next());
    m.on('click', 'counties-fill', (e) => {
      if (this.modeSubject.value === 'roam') return;
      const f = e.features?.[0]; if (f?.properties?.['active']) this.countyClickSubject.next(String(f.properties['id']));
    });
    m.on('mousemove', 'counties-fill', (e) => {
      const f = e.features?.[0]; const enabled = this.modeSubject.value !== 'roam' && f?.properties?.['active'];
      m.getCanvas().style.cursor = enabled ? 'pointer' : '';
      m.setFilter('county-hover', ['==', ['get', 'id'], enabled ? String(f?.properties?.['id']) : '']);
    });
    m.on('mouseleave', 'counties-fill', () => { m.getCanvas().style.cursor = ''; m.setFilter('county-hover', ['==', ['get', 'id'], '']); });
  }

  private syncCounties() {
    const src = this.source('counties'); if (!src) return;
    const features: Feature[] = this.counties.filter(c => c.displayGeometry).map(c => ({ type: 'Feature',
      geometry: c.displayGeometry as Geometry, properties: { id: c.id, name: c.name, active: c.active } }));
    src.setData({ type: 'FeatureCollection', features });
    try {
      this.source('country-mask')?.setData(buildCountryMask(features.map(f => f.geometry)));
    } catch {
      // Never obscure valid geography if an upstream geometry cannot be processed.
      this.source('country-mask')?.setData({ type: 'FeatureCollection', features: [] });
      this.statusSubject.next('map error: A határmaszk geometriája nem dolgozható fel.');
    }
  }

  private syncPlaces() {
    this.pins?.setPlaces(this.places);
    this.source('places')?.setData({ type: 'FeatureCollection', features: this.places.filter(hasMapLocation).map(p => ({
      type: 'Feature', id: placeKey(p), geometry: { type: 'Point', coordinates: p.location!.coordinates },
      properties: { key: placeKey(p), kind: p.kind, title: p.title, category: p.category },
    })) });
  }
  private geometryBounds(geometry: LooseGeometry): LngLatBounds | null {
    const bounds = new LngLatBounds(); let found = false;
    const visit = (c: unknown): void => {
      if (!Array.isArray(c)) return;
      if (typeof c[0] === 'number' && typeof c[1] === 'number' && Number.isFinite(c[0]) && Number.isFinite(c[1])) { bounds.extend([c[0],c[1]]); found = true; }
      else c.forEach(visit);
    };
    visit(geometry.coordinates); return found ? bounds : null;
  }
}
