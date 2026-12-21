import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AdminApiService, ScrapeRunSummary } from './admin-api.service';

@Component({
  standalone: true,
  imports: [DatePipe, FormsModule],
  template: `
    <header class="page-heading">
      <p class="eyebrow">ADATFELDOLGOZÁS</p>
      <h1>Futtatások</h1>
      <p>Státusz és időszak szerint szűrhető, redaktált futásösszesítések.</p>
    </header>
    <form class="filter-form" (ngSubmit)="filter()">
      <label>Állapot
        <select name="status" [(ngModel)]="status">
          <option value="">Mind</option><option value="completed">Sikeres</option>
          <option value="failed">Sikertelen</option><option value="running">Fut</option><option value="queued">Sorban</option>
        </select>
      </label>
      <label>Kezdés ettől<input name="startedAfter" type="datetime-local" [(ngModel)]="startedAfter"></label>
      <label>Kezdés eddig<input name="startedBefore" type="datetime-local" [(ngModel)]="startedBefore"></label>
      <button type="submit" [disabled]="busy()">Szűrés</button>
    </form>
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    <section class="panel table-wrap">
      <table>
        <thead><tr><th>Állapot</th><th>Kezdés</th><th>Vége</th><th>Forrás</th><th>Letöltött</th><th>Feldolgozott</th><th>Elfogadott</th><th>Quarantine</th><th>Költség</th></tr></thead>
        <tbody>
          @for (run of runs(); track run.id) {
            <tr>
              <td><span class="badge">{{ run.status }}</span><small>{{ run.errorCode }}</small></td>
              <td>{{ run.startedAt | date:'short' }}</td>
              <td>{{ run.completedAt ? (run.completedAt | date:'short') : '—' }}</td>
              <td><code>{{ run.sourceId }}</code></td>
              <td>{{ run.fetched }}</td><td>{{ run.parsed }}</td><td>{{ run.accepted }}</td>
              <td>{{ run.quarantined }}</td><td>{{ run.costEstimate }}</td>
            </tr>
          } @empty {
            <tr><td colspan="9">Nincs a szűrőnek megfelelő futás.</td></tr>
          }
        </tbody>
      </table>
    </section>
  `,
})
export class RunsComponent implements OnInit {
  private readonly api = inject(AdminApiService);
  readonly runs = signal<ScrapeRunSummary[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  status = '';
  startedAfter = '';
  startedBefore = '';

  async ngOnInit(): Promise<void> {
    await this.filter();
  }

  async filter(): Promise<void> {
    this.busy.set(true);
    this.error.set('');
    try {
      const filters: Record<string, string> = { limit: '200' };
      if (this.status) filters['status'] = this.status;
      if (this.startedAfter) filters['startedAfter'] = new Date(this.startedAfter).toISOString();
      if (this.startedBefore) filters['startedBefore'] = new Date(this.startedBefore).toISOString();
      this.runs.set(await this.api.runs(filters));
    } catch {
      this.error.set('A futások lekérése nem sikerült. Ellenőrizd az időszűrőket.');
    } finally {
      this.busy.set(false);
    }
  }
}
