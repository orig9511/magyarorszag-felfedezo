import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AdminApiService, DataSourceSummary, ScrapeRunSummary } from './admin-api.service';

@Component({
  standalone: true,
  imports: [DatePipe, RouterLink],
  template: `
    <header class="page-heading">
      <p class="eyebrow">VEZÉRLŐPULT</p>
      <h1>Rendszeráttekintés</h1>
      <p>Adatforrások és feldolgozási futások összesített, személyes adatot nem tartalmazó állapota.</p>
    </header>
    @if (error()) {
      <p class="error" role="alert">{{ error() }}</p>
    }
    <section class="metric-grid" aria-label="Összesített mutatók">
      <article class="metric"><span>Adatforrások</span><strong>{{ sources().length }}</strong></article>
      <article class="metric"><span>Jóváhagyásra vár</span><strong>{{ pendingSources() }}</strong></article>
      <article class="metric"><span>Engedélyezett</span><strong>{{ enabledSources() }}</strong></article>
      <article class="metric"><span>Legutóbbi futások</span><strong>{{ runs().length }}</strong></article>
    </section>
    <section class="panel">
      <div class="section-heading">
        <div><p class="eyebrow">ÁLLAPOT</p><h2>Legutóbbi futások</h2></div>
        <a routerLink="/runs">Minden futás</a>
      </div>
      @if (runs().length === 0) {
        <p class="empty">Nincs megjeleníthető futás.</p>
      } @else {
        <div class="table-wrap">
          <table>
            <thead><tr><th>Állapot</th><th>Kezdés</th><th>Forrásazonosító</th><th>Feldolgozva</th><th>Elutasítva</th></tr></thead>
            <tbody>
              @for (run of runs(); track run.id) {
                <tr>
                  <td><span class="badge">{{ run.status }}</span></td>
                  <td>{{ run.startedAt | date:'short' }}</td>
                  <td><code>{{ run.sourceId }}</code></td>
                  <td>{{ run.accepted }}</td>
                  <td>{{ run.quarantined }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    </section>
  `,
})
export class DashboardComponent implements OnInit {
  private readonly api = inject(AdminApiService);
  readonly sources = signal<DataSourceSummary[]>([]);
  readonly runs = signal<ScrapeRunSummary[]>([]);
  readonly error = signal('');
  readonly pendingSources = () => this.sources().filter(source => source.approvalStatus === 'draft').length;
  readonly enabledSources = () => this.sources().filter(source => source.enabled).length;

  async ngOnInit(): Promise<void> {
    try {
      const [sources, runs] = await Promise.all([this.api.sources(), this.api.runs({ limit: '10' })]);
      this.sources.set(sources);
      this.runs.set(runs);
    } catch {
      this.error.set('Az összesített adatok betöltése nem sikerült.');
    }
  }
}
