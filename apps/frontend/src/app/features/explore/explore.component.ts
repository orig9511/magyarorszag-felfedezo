import { Component, OnInit, OnDestroy, AfterViewInit, ViewChild, ElementRef, HostListener, ChangeDetectionStrategy, ChangeDetectorRef } from '@angular/core';
import { BehaviorSubject, Subject, EMPTY, startWith, catchError, combineLatest, distinctUntilChanged, filter, map, of, switchMap, takeUntil, tap, timer, merge } from 'rxjs';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { LucideDynamicIcon } from '@lucide/angular';
import { MapService, ViewportBounds } from '../../core/services/map.service';
import { CountyService, CountySummary, countySlug } from '../../core/services/county.service';
import { SettlementService } from '../../core/services/settlement.service';
import { Poi, POIService } from '../../core/services/poi.service';
import { Event as AppEvent, EventService } from '../../core/services/event.service';
import { MapMode, MapPlace, placeKey, viewportKey, visiblePlaces, ORGANIC_POI_CATEGORIES, isOrganicPoiCategory } from '../../core/services/discovery.model';
import { CATEGORIES } from '../landing/landing-content';
import { ICONS } from '../../shared/icons/icons';
import { CategoryIconComponent } from '../../shared/icons/category-icon.component';
import { CATEGORY_VISUALS, categoryVisual } from '../../core/config/category-visuals';
import type { MapTheme } from '../../core/config/map-config';
import { presentationEnabled, presentationEvents, presentationPois, presentationCityBounds } from './presentation-pilot';

type DatePreset = 'any' | 'today' | 'tomorrow' | 'nextDays' | 'fixed';
interface ExploreCard extends MapPlace {
  description?: string | null; attribution?: string | null; sponsored?: boolean; source?: string; website?: string | null; address?: string; phone?: string;
  startTime?: Date; endTime?: Date; venue?: string | null; settlement?: string | null; countyId?: string; imageUrl?: string;
}
interface CachedCards { at: number; cards: ExploreCard[] }
const cities = {
  budapest: { name: 'Budapest', lng: 19.055, lat: 47.499, zoom: 11 },
  debrecen: { name: 'Debrecen', lng: 21.626, lat: 47.535, zoom: 11 },
} as const;
const plain = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim();

@Component({
    selector: 'app-explore',
    imports: [CommonModule, RouterLink, CategoryIconComponent, LucideDynamicIcon],
    templateUrl: './explore.component.html', changeDetection: ChangeDetectionStrategy.Eager,
 styleUrls: ['./explore.component.scss']
})
export class ExploreComponent implements OnInit, AfterViewInit, OnDestroy {
  readonly icons = ICONS;
  readonly visualFor = categoryVisual;
  readonly categoryLegend = Object.values(CATEGORY_VISUALS).filter(c => c.key === 'event' || isOrganicPoiCategory(c.key));
  @ViewChild('mapElement', { static: true }) mapElement!: ElementRef<HTMLElement>;
  @ViewChild('selectionDetails') selectionDetails?: ElementRef<HTMLElement>;
  readonly categoryOptions = CATEGORIES.filter(c => isOrganicPoiCategory(c.key)).map(c => ({ key: c.key, name: c.name }));
  mode: MapMode = 'overview';
  mapZoom = 7;
  visibleCards: ExploreCard[] = [];
  poiAttributions: string[] = [];
  selectedCategories = new Set<string>();
  poiState: 'loading' | 'ready' | 'error' = 'ready';
  mapError = ''; countyError = ''; eventError = ''; poiError = ''; notice = '';
  mapTheme: MapTheme = 'light';
  basemapState: 'geometry' | 'loading' | 'ready' | 'fallback' | 'error' = 'geometry';
  counties: CountySummary[] = [];
  countyState: 'loading' | 'ready' | 'empty' | 'error' = 'loading';
  locationSearch = '';
  searchState: 'idle' | 'loading' = 'idle';
  private countyReload$ = new Subject<void>();
  private settlementSearch$ = new Subject<string>();
  selectedCounty?: CountySummary;
  selectedCard?: ExploreCard;
  introVisible = false;
  contentMode: 'all' | 'pois' | 'events' = 'all';
  mobileView: 'map' | 'list' = 'map';
  readonly presentationMode = typeof window !== 'undefined' && presentationEnabled(window.location.hostname, window.location.search);
  eventDatePreset: DatePreset = this.presentationMode ? 'any' : 'nextDays';
  eventDaysWindow = 7;
  eventFixedDate = '';
  resultLimit = this.presentationMode ? 50 : 20;
  private viewport?: ViewportBounds;
  private hasRenderedViewport = false;
  private activeCity: string | null = null;
  private pendingPlace: string | null = null;
  private moving = false;
  private reload$ = new Subject<void>();
  private destroy$ = new Subject<void>();
  private counties$ = new BehaviorSubject<CountySummary[] | null>(null);
  poiLoading = false;
  eventLoading = false;
  private poiCards: ExploreCard[] = [];
  private eventCards: ExploreCard[] = [];
  private eventReload$ = new Subject<void>();
  // Each viewport is a five-minute data snapshot; no persistent live connection.
  private poiCache = new Map<string, CachedCards>();
  private eventCache = new Map<string, CachedCards>();

  constructor(private mapService: MapService, private poiService: POIService, private eventService: EventService,
    private countyService: CountyService, private route: ActivatedRoute, private router: Router, private change: ChangeDetectorRef, private settlementService: SettlementService) {}

  get hasActiveFilters() { return this.selectedCategories.size > 0 || this.contentMode !== 'all' || this.eventDatePreset !== (this.presentationMode ? 'any' : 'nextDays') || this.eventDaysWindow !== 7 || !!this.locationSearch; }
  get showEventDateFilters() { return this.contentMode !== 'pois'; }
  get introAttractions() { return this.visibleCards.filter(c => c.kind === 'poi' && c.countyId === this.selectedCounty?.id).slice(0, 3); }
  get introEvents() { return this.visibleCards.filter(c => c.kind === 'event' && c.countyId === this.selectedCounty?.id && c.startTime && c.startTime.getTime() >= Date.now()).slice(0, 3); }
  get countyAttribution() { return this.selectedCounty?.attribution || this.counties.find(c => c.attribution)?.attribution || ''; }
  get introductionPlaceState() {
    if (this.contentMode === 'events') return 'A helyek megjelenítéséhez válaszd a Helyek vagy Minden módot.';
    if (this.poiLoading) return 'Helyek betöltése…';
    if (this.poiError) return this.poiError;
    return this.selectedCategories.size ? 'A szűrt térképnézetben nincs megjeleníthető hely ebből a vármegyéből.' : 'A látható területen nincs megjeleníthető hely ebből a vármegyéből.';
  }
  get introductionEventState() {
    if (this.contentMode === 'pois') return 'Az események megjelenítéséhez válts Minden vagy Események módra.';
    if (this.eventLoading) return 'Események betöltése…';
    if (this.eventError) return this.eventError;
    return 'A választott időszakban és térképnézetben nincs megjeleníthető közelgő esemény ebből a vármegyéből.';
  }
  categoryLabel(key: string) { return key === 'event' ? 'Esemény' : this.categoryOptions.find(c => c.key === key)?.name ?? key; }
  hasCategory(key: string) { return this.selectedCategories.has(key); }
  cardKey(_index: number, card: ExploreCard) { return placeKey(card); }
  safeUrl(url?: string | null) { return url && /^https?:\/\//i.test(url) ? url : null; }
  osmLink(card: ExploreCard) { const c = card.location?.coordinates; return c ? `https://www.openstreetmap.org/?mlat=${c[1]}&mlon=${c[0]}#map=17/${c[1]}/${c[0]}` : null; }
  formatEventDate(date?: Date) { return date && Number.isFinite(date.getTime()) ? new Intl.DateTimeFormat('hu-HU', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Europe/Budapest' }).format(date) : ''; }
  get presentationFallback() { return this.presentationMode && !!this.activeCity && !!this.mapError && !this.hasRenderedViewport; }
  fallbackPosition(card: ExploreCard, axis: 'x' | 'y') {
    const b = presentationCityBounds(this.activeCity ?? '');
    const c = card.location?.coordinates;
    if (!b || !c) return 50;
    return axis === 'x' ? 100 * (c[0] - b.minLng) / (b.maxLng - b.minLng) : 100 * (b.maxLat - c[1]) / (b.maxLat - b.minLat);
  }
  get canRetryBasemap() { return this.mapService.canRetryBasemap; }
  retryBasemap() { this.mapService.retryBasemap(); }
  toggleMapTheme() { this.mapService.setTheme(this.mapTheme === 'light' ? 'dark' : 'light'); }

  ngOnInit() {
    this.mapService.theme$.pipe(takeUntil(this.destroy$)).subscribe(theme => { this.mapTheme = theme; this.change.markForCheck(); });
    this.mapService.basemap$.pipe(takeUntil(this.destroy$)).subscribe(state => { this.basemapState = state; this.change.markForCheck(); });
    this.mapService.mode$.pipe(takeUntil(this.destroy$)).subscribe(mode => {
      this.mode = mode;
      this.change.markForCheck();
      if (mode !== 'roam') { this.poiCards = []; this.eventCards = []; this.poiLoading = false; this.eventLoading = false; this.visibleCards = []; this.poiAttributions = []; this.selectedCard = undefined; this.mapService.setPlaces([]); }
      this.reload$.next();
    });
    this.mapService.status$.pipe(takeUntil(this.destroy$)).subscribe(status => {
      this.moving = status === 'moving';
      this.mapError = status.startsWith('map error:') ? status : '';
      this.change.markForCheck();
      if (this.presentationFallback) { this.mobileView = 'list'; this.reload$.next(); }
      else if (this.moving) this.reload$.next();
    });
    this.mapService.viewportChange$.pipe(takeUntil(this.destroy$)).subscribe(v => {
      this.hasRenderedViewport = true; this.viewport = v; this.mapZoom = v.zoom; this.reload$.next();
    });
    this.countyReload$.pipe(startWith(undefined), switchMap(() => {
      this.countyState = 'loading';
      this.countyError = '';
      this.change.markForCheck();
      return this.countyService.getAllCounties().pipe(catchError(() => of(null)));
    }), takeUntil(this.destroy$)).subscribe(result => {
      const counties = result ?? [];
      this.countyState = !result ? 'error' : counties.length ? 'ready' : 'empty';
      this.countyError = result ? '' : 'A vármegyehatárok nem tölthetők be.';
      this.counties = counties;
      this.mapService.setCounties(counties);
      this.counties$.next(result);
      this.change.markForCheck();
    });
    this.settlementSearch$.pipe(switchMap(query => {
      this.searchState = 'idle';
      if (!query) return EMPTY;
      this.searchState = 'loading';
      return this.settlementService.search(query).pipe(
        map(items => ({ items, query })),
        catchError(() => of({ items: null, query })),
      );
    }), takeUntil(this.destroy$)).subscribe(({items, query}) => {
      this.searchState = 'idle';
      if (items === null) this.notice = 'A településkeresés most nem érhető el.';
      else {
        const match = items.find(item => plain(item.name) === plain(query)) ?? items[0];
        if (match?.centroid) {
          this.removeCounty();
          this.mapService.flyTo(...match.centroid.coordinates, 12);
          this.mobileView = 'map';
        } else this.notice = 'Nincs ilyen település, vármegye vagy betöltött hely.';
      }
      this.change.markForCheck();
    });
    this.route.queryParamMap.pipe(takeUntil(this.destroy$)).subscribe(params => {
      this.pendingPlace = params.get('place');
      const requested = (params.get('category') || '').split(',').filter(Boolean);
      const known = new Set(this.categoryOptions.map(c => c.key));
      this.selectedCategories = new Set(requested.filter(c => known.has(c)));
      if (requested.includes('event')) this.contentMode = 'events';
      this.reload$.next();
    });
    combineLatest([
      this.route.queryParamMap.pipe(map(p => p.get('county')), distinctUntilChanged()),
      this.counties$.pipe(filter((c): c is CountySummary[] => c !== null)),
    ]).pipe(switchMap(([slug, counties]) => {
      if (!slug) { this.selectedCounty = undefined; this.introVisible = false; this.mapService.clearCountyDetail(); return EMPTY; }
      const county = counties.find(c => countySlug(c) === slug);
      if (!county || !county.active) { this.notice = 'Ez a vármegye jelenleg nem választható.'; return EMPTY; }
      const geometry = county.displayGeometry ? of({ geometry: county.displayGeometry }) : this.countyService.getCountyGeometry(county.id);
      return geometry.pipe(tap(g => {
        if (!g?.geometry) { this.notice = 'A vármegye geometriája nem érhető el.'; this.change.markForCheck(); return; }
        this.selectedCounty = county;
        this.introVisible = true;
        this.mobileView = 'map';
        this.mapService.showCountyDetail(county.id, g.geometry);
        this.change.markForCheck();
      }), catchError(() => { this.notice = 'A vármegye részletei nem tölthetők be.'; this.change.markForCheck(); return EMPTY; }));
    }), takeUntil(this.destroy$)).subscribe();
    this.mapService.countyClick$.pipe(takeUntil(this.destroy$)).subscribe(id => this.chooseCounty(id));
    this.mapService.placeClick$.pipe(takeUntil(this.destroy$)).subscribe(key => {
      const card = this.visibleCards.find(c => placeKey(c) === key);
      if (card) this.selectCard(card, false);
    });
    this.mapService.placeDetails$.pipe(takeUntil(this.destroy$)).subscribe(key => {
      const card = this.visibleCards.find(c => placeKey(c) === key);
      if (card) {
        this.selectCard(card, false); this.mobileView = 'list';
        requestAnimationFrame(() => this.selectionDetails?.nativeElement.focus({ preventScroll: true }));
      }
    });
    this.mapService.popupClosed$.pipe(takeUntil(this.destroy$)).subscribe(() => { this.selectedCard = undefined; this.change.markForCheck(); });
    // Separate source streams: event latency and date changes cannot gate or restart POIs.
    this.reload$.pipe(switchMap(() => {
      if (this.mode !== 'roam' || this.moving || !this.viewport) return EMPTY;
      return timer(this.presentationMode ? 30 : 400).pipe(switchMap(() => {
        const v = { ...this.viewport! }, categories = [...this.selectedCategories].filter(isOrganicPoiCategory).sort();
        this.poiError = ''; this.poiLoading = this.contentMode !== 'events';
        if (this.contentMode === 'events') { this.poiCards = []; return of([] as ExploreCard[]); }
        const key = viewportKey(v, categories);
        const cached = this.poiCache.get(key);
        if (cached && Date.now() - cached.at < 300000) return of(cached.cards);
        this.poiCards = visiblePlaces(this.poiCards, v).filter(card => !categories.length || categories.includes(card.category));
        this.publishResults();
        const request = this.presentationMode
          ? of(presentationPois.filter(p => !categories.length || categories.includes(p.category)))
          : this.poiService.getPOIsByViewport(v.minLat, v.maxLat, v.minLng, v.maxLng, categories.length ? categories : [...ORGANIC_POI_CATEGORIES]);
        return request.pipe(
          map(pois => visiblePlaces(pois.filter(p => isOrganicPoiCategory(p.category)).map(p => this.poiToCard(p)), v)),
          tap(cards => this.cacheCards(this.poiCache, key, cards)),
          catchError(() => { this.poiError = 'A helyek nem tölthetők be. Próbáld újra.'; return of([] as ExploreCard[]); }),
        );
      }));
    }), takeUntil(this.destroy$)).subscribe(cards => {
      this.poiCards = cards.filter(card => isOrganicPoiCategory(card.category)); this.poiLoading = false; this.publishResults();
    });
    merge(this.reload$, this.eventReload$).pipe(switchMap(() => {
      // Drop only event results as soon as their date/filter changes; leave POIs untouched.
      this.eventCards = []; this.eventError = ''; this.eventLoading = false; this.publishResults();
      if (this.mode !== 'roam' || this.moving || !this.viewport || this.contentMode === 'pois') return EMPTY;
      this.eventLoading = true;
      return timer(this.presentationMode ? 30 : 400).pipe(switchMap(() => {
        const v = { ...this.viewport! };
        const dateOptions = this.getEventDateOptions();
        const key = viewportKey(v, [this.eventDatePreset, JSON.stringify(dateOptions)]);
        const cached = this.eventCache.get(key);
        if (cached && Date.now() - cached.at < 300000) return of(cached.cards);
        const request = this.presentationMode
          ? of(presentationEvents(dateOptions))
          : this.eventService.getEventsByViewport(v.minLat, v.minLng, v.maxLat, v.maxLng, dateOptions);
        return request.pipe(
          map(events => visiblePlaces(events.map(e => this.eventToCard(e)), v)),
          tap(cards => this.cacheCards(this.eventCache, key, cards)),
          catchError(() => { this.eventError = 'Az események nem tölthetők be. Próbáld újra.'; return of([] as ExploreCard[]); }),
        );
      }));
    }), takeUntil(this.destroy$)).subscribe(cards => {
      this.eventCards = cards; this.eventLoading = false; this.publishResults();
    });
  }
  private cacheCards(cache: Map<string, CachedCards>, key: string, cards: ExploreCard[]) {
    if (cache.size >= 20) cache.delete(cache.keys().next().value!);
    cache.set(key, { at: Date.now(), cards });
  }
  private publishResults() {
    this.change.markForCheck();
    const cards = this.mode === 'roam' ? [...this.poiCards, ...this.eventCards] : [];
    const query = plain(this.locationSearch);
    this.visibleCards = cards.filter(card => !query || plain(card.title).includes(query)).sort((a,b) => a.title.localeCompare(b.title, 'hu') || placeKey(a).localeCompare(placeKey(b)));
    this.poiAttributions = [...new Set(this.visibleCards.map(card => card.attribution).filter((value): value is string => !!value))];
    this.poiState = this.poiLoading || this.eventLoading ? 'loading' : this.poiError && this.eventError ? 'error' : 'ready';
    this.mapService.setPlaces(this.visibleCards);
    if (this.pendingPlace) {
      const match = this.visibleCards.find(card => card.kind === 'poi' && card.id === this.pendingPlace);
      if (match) { this.pendingPlace = null; this.selectCard(match, false); }
    }
    if (this.selectedCard) {
      const key = placeKey(this.selectedCard);
      this.selectedCard = this.visibleCards.find(c => placeKey(c) === key);
      this.mapService.selectPlace(this.selectedCard ? key : null);
    }
  }

  ngAfterViewInit() {
    this.mapService.initializeMap(this.mapElement.nativeElement);
    this.route.queryParamMap.pipe(map(params => params.get('city')), distinctUntilChanged(), takeUntil(this.destroy$))
      .subscribe(city => {
        this.activeCity = city;
        if (city === 'budapest' || city === 'debrecen') {
          const destination = cities[city];
          if (this.presentationMode) { this.viewport = presentationCityBounds(city); this.mapZoom = destination.zoom; }
          this.mapService.flyTo(destination.lng, destination.lat, destination.zoom);
          this.mobileView = this.presentationFallback ? 'list' : 'map';
          if (this.presentationMode) this.reload$.next();
          this.change.markForCheck();
        }
      });
  }
  ngOnDestroy() { this.destroy$.next(); this.destroy$.complete(); this.mapService.destroy(); }
  @HostListener('document:keydown.escape') onEscape() { this.closeDetail(); }
  private updateQuery(params: Record<string,string|null>) { this.router.navigate([], { relativeTo: this.route, queryParams: params, queryParamsHandling: 'merge' }); }
  chooseCounty(id: string) { const c = this.counties.find(c => c.id === id && c.active); if (c) { this.notice = ''; this.settlementSearch$.next(''); this.updateQuery({ county: countySlug(c), city: null, place: null }); } }
  reloadCounties() { this.countyReload$.next(); }
  searchLocation(value: string) {
    const q = plain(value);
    this.settlementSearch$.next('');
    this.notice = '';
    if (!q) return;
    if (q === 'budapest' || q === 'debrecen') {
      const destination = cities[q];
      if (this.activeCity === q) this.mapService.flyTo(destination.lng, destination.lat, destination.zoom);
      else this.updateQuery({ county: null, city: q, place: null });
      this.mobileView = 'map';
      return;
    }
    const county = this.counties.find(c => plain(c.name) === q || countySlug(c) === q)
      ?? this.counties.find(c => plain(c.name).startsWith(q));
    if (county?.active) { this.chooseCounty(county.id); return; }
    const places = [...this.poiCards, ...this.eventCards];
    const poi = places.find(card => plain(card.title) === q)
      ?? places.find(card => plain(card.title).includes(q));
    if (poi) { this.selectCard(poi, true); return; }
    this.settlementSearch$.next(value.trim());
  }
  filterPlaces(value: string) {
    this.locationSearch = value;
    this.resultLimit = 20;
    this.publishResults();
  }
  toggleCategory(category: string, on: boolean) {
    const next = new Set(this.selectedCategories); if (on && isOrganicPoiCategory(category)) next.add(category); else next.delete(category);
    this.updateQuery({ category: [...next].sort().join(',') || null });
  }
  setContentMode(mode: 'all' | 'pois' | 'events') { this.contentMode = mode; this.updateQuery({ category: [...this.selectedCategories].join(',') || null }); this.reload$.next(); }
  resetFilters() { this.contentMode = 'all'; this.eventDatePreset = this.presentationMode ? 'any' : 'nextDays'; this.eventDaysWindow = 7; this.eventFixedDate = ''; this.selectedCategories.clear(); this.locationSearch = ''; this.updateQuery({ category: null }); this.reload$.next(); }
  removeCounty() { this.updateQuery({ county: null }); }
  dismissIntroduction() { this.introVisible = false; }
  showWholeCountry() { this.selectedCounty = undefined; this.introVisible = false; this.closeDetail(); this.updateQuery({ county: null, city: null, place: null }); this.mobileView = 'map'; this.mapService.resetView(); }
  showMore() { this.resultLimit += 20; }
  retry() { this.poiCache.clear(); this.eventCache.clear(); this.reload$.next(); }
  selectCard(card: ExploreCard, fly: boolean) {
    this.selectedCard = card; this.mapService.selectPlace(placeKey(card)); this.change.markForCheck();
    const c = card.location?.coordinates;
    if (fly && c && !this.presentationFallback) { this.mapService.flyTo(c[0], c[1], Math.max(this.mapZoom, 12)); this.mobileView = 'map'; }
  }
  closeDetail() { this.selectedCard = undefined; this.mapService.selectPlace(null); }
  hoverCard(card: ExploreCard | null) { this.mapService.highlightPlace(card ? placeKey(card) : null); }
  setMobileView(view: 'map' | 'list') { this.mobileView = view; }
  setEventDatePreset(preset: DatePreset) { this.eventDatePreset = preset; if (preset !== 'fixed') this.eventFixedDate = ''; this.eventReload$.next(); }
  onEventDaysWindowChange(days: number) { this.eventDaysWindow = Math.max(1, Math.min(30, days)); this.eventDatePreset = 'nextDays'; this.eventReload$.next(); }
  onFixedDateChange(value: string) { this.eventFixedDate = value; this.eventDatePreset = value ? 'fixed' : 'any'; this.eventReload$.next(); }
  private dateOnly(date: Date) { return new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Budapest', year: 'numeric', month: '2-digit', day: '2-digit' }).format(date); }
  private getEventDateOptions(now = new Date()): { dateFrom?: string; dateTo?: string } {
    if (this.eventDatePreset === 'any') return {};
    const today = this.dateOnly(now);
    const addDays = (day: string, count: number) => {
      const date = new Date(`${day}T00:00:00Z`);
      date.setUTCDate(date.getUTCDate() + count);
      return date.toISOString().slice(0, 10);
    };
    const from = this.eventDatePreset === 'fixed' ? this.eventFixedDate :
      this.eventDatePreset === 'tomorrow' ? addDays(today, 1) : today;
    if (!from) return {};
    return { dateFrom: from, dateTo: this.eventDatePreset === 'nextDays' ? addDays(from, this.eventDaysWindow - 1) : from };
  }
  private poiToCard(p: Poi): ExploreCard { return { kind: 'poi', id: p.id, title: p.name, category: p.category, description: p.description,
    attribution: p.attribution, sponsored: p.sponsored, source: p.source ?? undefined, website: p.website || p.sourceUrl, address: p.address, phone: p.phone, location: p.location, countyId: p.countyId, imageUrl: p.imageUrl }; }
  private eventToCard(e: AppEvent): ExploreCard { return { kind: 'event', id: e.id, title: e.title, category: 'event', description: e.description,
    sponsored: e.sponsored, source: 'events', attribution: this.presentationMode ? 'Szerkesztői bemutatóadat (2026.12.24.) – ellenőrizd a hivatalos programoldalt.' : undefined, website: e.sourceUrl, location: e.location, startTime: new Date(e.startTime),
    endTime: e.endTime ? new Date(e.endTime) : undefined, venue: e.venue, settlement: e.settlement, countyId: e.countyId }; }
}
