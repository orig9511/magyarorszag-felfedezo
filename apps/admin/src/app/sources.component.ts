import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AdminApiService, DataSourcePolicy, DataSourceSummary } from './admin-api.service';

@Component({
  standalone: true,
  imports: [DatePipe, FormsModule],
  template: `
    <header class="page-heading">
      <p class="eyebrow">ADATFELÜGYELET</p>
      <h1>Adatforrások</h1>
      <p>A módosított szabályzat újra jogi felülvizsgálatot igényel. Jóváhagyás önmagában nem indít külső lekérést.</p>
    </header>
    @if (notice()) { <p class="notice" role="status">{{ notice() }}</p> }
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    @if (sources().length === 0) {
      <section class="panel empty">Nincs adatforrás a nyilvántartásban.</section>
    }
    <div class="source-list">
      @for (source of sources(); track source.id) {
        <article class="panel source-card">
          <div class="source-heading">
            <div>
              <p class="eyebrow">{{ source.originHost }} · {{ source.adapterType }}</p>
              <h2>{{ source.name }}</h2>
            </div>
            <span class="badge" [class.badge-live]="source.enabled">{{ source.enabled ? 'engedélyezett' : source.approvalStatus }}</span>
          </div>
          <dl class="source-meta">
            <div><dt>Tulajdonos</dt><dd>{{ source.owner }}</dd></div>
            <div><dt>Havi lekérési keret</dt><dd>{{ source.requestBudget }}</dd></div>
            <div><dt>Havi költséglimit</dt><dd>{{ source.monthlyCostCap }}</dd></div>
            <div><dt>Jogi felülvizsgálat</dt><dd>{{ source.reviewedAt ? (source.reviewedAt | date:'short') : 'nincs' }}</dd></div>
          </dl>
          @if (editingId() === source.id) {
            <form class="policy-form" (ngSubmit)="savePolicy(source)">
              <label>Adapter
                <select name="adapterType" [(ngModel)]="draft.adapterType">
                  <option value="api">API JSON</option><option value="rss">RSS</option>
                  <option value="ics">ICS</option><option value="jsonld">JSON-LD</option><option value="html">HTML JSON-LD</option>
                </select>
              </label>
              <label>Elérési mód
                <select name="accessMethod" [(ngModel)]="draft.accessMethod">
                  <option value="https">HTTPS</option><option value="fixture">Szintetikus fixture</option>
                </select>
              </label>
              <label>Adatgazda<input name="owner" required maxlength="256" [(ngModel)]="draft.owner"></label>
              <label>Jogalap<textarea name="legalBasis" maxlength="2000" [(ngModel)]="draft.legalBasis"></textarea></label>
              <label>Licenc URL<input name="licenseUrl" type="url" [(ngModel)]="draft.licenseUrl"></label>
              <label>Forrásmegjelölés<textarea name="attribution" maxlength="2000" [(ngModel)]="draft.attribution"></textarea></label>
              <label>Robots policy
                <select name="robotsPolicy" [(ngModel)]="draft.robotsPolicy">
                  <option value="unknown">Ismeretlen</option><option value="allowed">Engedélyezett</option><option value="disallowed">Tiltott</option>
                </select>
              </label>
              <label>Havi lekérési keret<input name="requestBudget" type="number" min="0" max="100000" required [(ngModel)]="draft.requestBudget"></label>
              <label>Havi költséglimit<input name="monthlyCostCap" type="number" min="0" max="100000" step="0.01" required [(ngModel)]="draft.monthlyCostCap"></label>
              <div class="actions">
                <button type="submit" [disabled]="busy()">Mentés piszkozatként</button>
                <button type="button" class="secondary" (click)="editingId.set('')">Mégse</button>
              </div>
            </form>
          } @else {
            <div class="actions">
              <button type="button" class="secondary" (click)="edit(source)">Szabályzat szerkesztése</button>
              @if (source.approvalStatus === 'draft') {
                <button type="button" (click)="approve(source)" [disabled]="busy()">Jogi jóváhagyás</button>
              }
              @if (source.approvalStatus === 'approved') {
                <button type="button" class="secondary" (click)="setEnabled(source, !source.enabled)" [disabled]="busy()">
                  {{ source.enabled ? 'Forrás letiltása' : 'Forrás engedélyezése' }}
                </button>
              }
              @if (source.approvalStatus !== 'rejected') {
                <button type="button" class="danger" (click)="reject(source)" [disabled]="busy()">Elutasítás</button>
              }
            </div>
          }
        </article>
      }
    </div>
  `,
})
export class SourcesComponent implements OnInit {
  private readonly api = inject(AdminApiService);
  readonly sources = signal<DataSourceSummary[]>([]);
  readonly editingId = signal('');
  readonly busy = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  draft: DataSourcePolicy = this.emptyDraft();

  async ngOnInit(): Promise<void> {
    await this.refresh();
  }

  edit(source: DataSourceSummary): void {
    this.draft = {
      adapterType: source.adapterType,
      accessMethod: source.accessMethod,
      legalBasis: source.legalBasis ?? '',
      licenseUrl: source.licenseUrl ?? '',
      attribution: source.attribution ?? '',
      robotsPolicy: source.robotsPolicy ?? 'unknown',
      requestBudget: source.requestBudget,
      monthlyCostCap: source.monthlyCostCap,
      owner: source.owner,
    };
    this.editingId.set(source.id);
  }

  async savePolicy(source: DataSourceSummary): Promise<void> {
    await this.perform(async () => {
      await this.api.updateSourcePolicy(source.id, this.draft);
      this.editingId.set('');
      this.notice.set('A szabályzat piszkozatként mentve; ismételt jóváhagyás szükséges.');
    });
  }

  async approve(source: DataSourceSummary): Promise<void> {
    await this.perform(async () => {
      await this.api.approveSource(source.id);
      this.notice.set('A forrás jóváhagyva, de külső lekérésre külön engedélyezendő.');
    });
  }

  async setEnabled(source: DataSourceSummary, enabled: boolean): Promise<void> {
    await this.perform(async () => {
      await this.api.setSourceEnabled(source.id, enabled);
      this.notice.set(enabled ? 'A forrás engedélyezve.' : 'A forrás letiltva.');
    });
  }

  async reject(source: DataSourceSummary): Promise<void> {
    const reasonCode = window.prompt(
      'Elutasítási kód: license_unclear, consent_missing, robots_disallows, terms_unclear vagy other',
    );
    if (!reasonCode) {
      return;
    }
    await this.perform(async () => {
      await this.api.rejectSource(source.id, reasonCode);
      this.notice.set('A forrás elutasítva és letiltva.');
    });
  }

  private async refresh(): Promise<void> {
    try {
      this.sources.set(await this.api.sources());
    } catch {
      this.error.set('Az adatforrások betöltése nem sikerült.');
    }
  }

  private async perform(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      await action();
      await this.refresh();
    } catch {
      this.error.set('A művelet nem sikerült. Ellenőrizd a jogosultságot és az adatokat.');
    } finally {
      this.busy.set(false);
    }
  }

  private emptyDraft(): DataSourcePolicy {
    return {
      adapterType: 'rss',
      accessMethod: 'https',
      legalBasis: '',
      licenseUrl: '',
      attribution: '',
      robotsPolicy: 'unknown',
      requestBudget: 0,
      monthlyCostCap: 0,
      owner: '',
    };
  }
}
