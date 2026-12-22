import { CommonModule } from '@angular/common';
import { Component } from '@angular/core';

type OperationsTab = 'sources' | 'ai' | 'moderation';

@Component({
  selector: 'app-data-operations',
  standalone: true,
  imports: [CommonModule],
  template: `
    <section class="operations" aria-labelledby="operations-title">
      <header class="heading">
        <div>
          <p class="eyebrow">MOMAP / DATA INTELLIGENCE</p>
          <h2 id="operations-title">Adatüzemeltetési központ</h2>
          <p>Források, feldolgozási feladatok és publikálás előtti ellenőrzés.</p>
        </div>
        <span class="fixture-banner" role="status">DEMO · kizárólag fixture adatok · csak olvasás</span>
      </header>

      <nav class="tabs" aria-label="Adatüzemeltetési nézetek">
        <button type="button" [class.active]="tab === 'sources'" (click)="tab = 'sources'">Források</button>
        <button type="button" [class.active]="tab === 'ai'" (click)="tab = 'ai'">AI feladatok és költség</button>
        <button type="button" [class.active]="tab === 'moderation'" (click)="tab = 'moderation'">Moderáció és pillanatkép</button>
      </nav>

      <ng-container [ngSwitch]="tab">
        <section *ngSwitchCase="'sources'" aria-labelledby="sources-title">
          <div class="section-title">
            <div>
              <h3 id="sources-title">Forrásjelöltek és ellenőrzési előzmények</h3>
              <p>Csak külön jóváhagyott forrás indíthatna beszerzést. Ez a nézet nem indít kérést.</p>
            </div>
            <button type="button" disabled title="A hitelesített forrás-API még nincs bekötve">Forrásjelölt rögzítése</button>
          </div>
          <div class="table-wrap">
            <table>
              <thead><tr><th>Forrásjelölt</th><th>Állapot</th><th>Beszerzés</th><th>Ütemezés</th><th>Jogellenőrzés és legutóbbi futás</th></tr></thead>
              <tbody>
                <tr *ngFor="let source of sources">
                  <td><strong>{{ source.name }}</strong><small>{{ source.url }}</small></td>
                  <td><span class="pill" [class.warn]="source.status !== 'Jóváhagyott · fixture'">{{ source.status }}</span></td>
                  <td>{{ source.method }}</td>
                  <td>{{ source.schedule }}</td>
                  <td>
                    <small>Hozzáférés: {{ source.accessRights }}</small>
                    <small>Kinyerés: {{ source.extractionRights }}</small>
                    <small>Tárolás: {{ source.storageRights }}</small>
                    <small>Újraközlés: {{ source.republicationRights }}</small>
                    <small>{{ source.lastRun }}</small>
                  </td>
                </tr>
              </tbody>
            </table>
          </div>

          <h4>Mintafutások és hibák</h4>
          <div class="run" *ngFor="let run of sourceRuns">
            <div><strong>{{ run.source }}</strong><small>{{ run.id }} · {{ run.time }}</small></div>
            <span class="pill" [class.warn]="run.status !== 'Sikeres minta'">{{ run.status }}</span>
            <p>{{ run.detail }}</p>
          </div>
        </section>

        <section *ngSwitchCase="'ai'" aria-labelledby="ai-title">
          <div class="section-title">
            <div>
              <h3 id="ai-title">AI feladatok és költségkorlátok</h3>
              <p>Alapértelmezésben nincs fizetős API-hívás; a bemutatott feladatok nem futottak le.</p>
            </div>
            <span class="pill safe">API: kikapcsolva</span>
          </div>

          <div class="stats">
            <article><span>Engedélyezett API-keret</span><strong>€0</strong><small>Nincs fizetős tartalékkeret</small></article>
            <article><span>Elszámolt költés</span><strong>€0</strong><small>Fixture nézet · tényleges számla nincs</small></article>
            <article><span>Provider</span><strong>Nincs</strong><small>Titok nem tárolható a böngészőben</small></article>
          </div>
          <fieldset class="provider-settings" disabled>
            <legend>Gateway és költségbeállítások · nem konfigurálható demo</legend>
            <label>Gateway mód <input value="Disabled" /></label>
            <label>Fizetős API-korlát (EUR) <input type="number" value="0" /></label>
            <small>A beállításokat csak hitelesített, szerveroldali API kezelheti; provider-kulcsot a frontend nem fogad.</small>
          </fieldset>

          <div class="section-title">
            <div><h4>Feladatpéldák</h4><p>Export/import csak szerveroldali hash-, séma- és idempotencia-ellenőrzéssel engedélyezhető.</p></div>
            <div class="actions">
              <button type="button" disabled title="A batch API nincs bekötve">Batch export</button>
              <button type="button" disabled title="A batch API nincs bekötve">Eredmény importálása</button>
            </div>
          </div>
          <div class="table-wrap">
            <table>
              <thead><tr><th>Feladat</th><th>Mód</th><th>Állapot</th><th>Keret</th><th>Audit</th></tr></thead>
              <tbody>
                <tr *ngFor="let job of aiJobs">
                  <td><strong>{{ job.name }}</strong><small>{{ job.id }}</small></td>
                  <td>{{ job.mode }}</td>
                  <td><span class="pill warn">{{ job.status }}</span></td>
                  <td>€0</td>
                  <td>{{ job.audit }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </section>

        <section *ngSwitchDefault aria-labelledby="moderation-title">
          <div class="section-title">
            <div>
              <h3 id="moderation-title">Moderációs minták és publikációs állapot</h3>
              <p>A döntések, duplikátum-feloldás és esemény-életciklus módosítása nincs engedélyezve.</p>
            </div>
            <span class="pill warn">Publikációs snapshot: nincs · fixture</span>
          </div>

          <div class="review-grid">
            <article class="evidence" *ngFor="let item of moderationItems">
              <div class="review-heading">
                <div><span class="eyebrow">{{ item.kind }}</span><h4>{{ item.title }}</h4></div>
                <span class="pill warn">{{ item.status }}</span>
              </div>
              <div class="comparison">
                <div><span>Forrásbizonyíték</span><p>{{ item.sourceEvidence }}</p></div>
                <div><span>Normalizált adat</span><p>{{ item.normalizedEvidence }}</p></div>
              </div>
              <p class="context">{{ item.context }}</p>
              <div class="actions">
                <button type="button" disabled title="Moderációs végpont és szerveroldali RBAC szükséges">Döntés rögzítése</button>
                <button type="button" disabled title="Auditált döntési végpont szükséges">Duplikátum feloldása</button>
              </div>
            </article>
          </div>

          <div class="snapshot">
            <div><span class="eyebrow">AKTUÁLIS ÁLLAPOT</span><h4>Nyilvános snapshot</h4><p>Nincs aktív fixture snapshot. Éles adat csak jóváhagyott, ellenőrzött publikálással jelenhetne meg.</p></div>
            <dl><div><dt>Legutóbbi verzió</dt><dd>nincs</dd></div><div><dt>Ellenőrzőösszeg</dt><dd>nincs</dd></div><div><dt>Visszaállítás</dt><dd>nem elérhető</dd></div></dl>
          </div>
        </section>
      </ng-container>
    </section>
  `,
  styles: [`
    :host{display:block;margin:34px 0;padding:24px;background:#142119;border:1px solid #38503e;border-radius:16px}
    .heading,.section-title,.review-heading{display:flex;align-items:flex-start;justify-content:space-between;gap:18px}
    .heading{flex-wrap:wrap;margin-bottom:20px}.eyebrow{font-size:11px;letter-spacing:1.6px;color:#9abca0;text-transform:uppercase}
    h2{margin:5px 0;font-size:26px}.heading p,.section-title p,.snapshot p{margin:5px 0;color:#a4b7a6}
    .fixture-banner{padding:9px 12px;border:1px solid #927446;border-radius:20px;color:#f1d59c;font-size:12px}
    .tabs{display:flex;gap:8px;flex-wrap:wrap;margin:20px 0}.tabs button{background:transparent;border:1px solid #4a6351;color:#d6e5d7}
    .tabs button.active{background:#c4f1b6;color:#112018}
    button{border:0;border-radius:8px;padding:10px 14px;background:#c4f1b6;color:#112018;font-weight:700}
    button:disabled{opacity:.5;cursor:not-allowed;background:#415146;color:#d0d9d1}
    h3{margin:10px 0;font-size:20px}h4{margin:20px 0 10px}.section-title{align-items:center;margin:20px 0}
    .table-wrap{overflow-x:auto;border:1px solid #314a37;border-radius:10px}
    table{width:100%;border-collapse:collapse;min-width:760px;text-align:left}th,td{padding:13px;border-bottom:1px solid #314a37;vertical-align:top}
    th{font-size:12px;color:#a4b7a6}td{font-size:13px}td small,.run small,.stats small{display:block;margin-top:5px;color:#9db19f}
    .pill{display:inline-block;padding:6px 9px;border:1px solid #45634b;border-radius:18px;color:#bbd6bd;font-size:12px;white-space:nowrap}
    .pill.warn{border-color:#927446;color:#f1d59c}.pill.safe{border-color:#45634b}
    .run{display:grid;grid-template-columns:1fr auto;gap:8px 14px;padding:14px 0;border-bottom:1px solid #314a37}
    .run p{grid-column:1/-1;margin:0;color:#a4b7a6;font-size:13px}
    .stats{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:12px;margin:18px 0}
    .stats article,.evidence,.snapshot{padding:16px;background:#19291f;border:1px solid #314a37;border-radius:11px}
    .stats span{display:block;color:#a6bbaa;font-size:13px}.stats strong{display:block;margin:8px 0;font-size:26px}
    .provider-settings{display:flex;gap:14px;flex-wrap:wrap;margin:15px 0;padding:14px;border:1px solid #314a37;border-radius:10px}
    .provider-settings legend,.provider-settings small{color:#a4b7a6}.provider-settings label{display:grid;gap:6px;color:#a4b7a6;font-size:12px}
    .provider-settings input{padding:9px;border:1px solid #4a6351;border-radius:7px;background:#101a14;color:#d6e5d7}
    .actions{display:flex;gap:8px;flex-wrap:wrap}
    .review-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px}
    .review-heading{align-items:center}.review-heading h4{margin:5px 0}
    .comparison{display:grid;grid-template-columns:1fr 1fr;gap:10px;margin:14px 0}
    .comparison div{padding:10px;background:#101a14;border-radius:8px}.comparison span{font-size:11px;color:#a4b7a6}
    .comparison p,.context{font-size:13px;overflow-wrap:anywhere}
    .context{color:#a4b7a6}.snapshot{display:grid;grid-template-columns:1fr 1fr;gap:20px;margin-top:16px}
    dl{margin:0}dl div{display:flex;justify-content:space-between;gap:10px;padding:8px;border-bottom:1px solid #314a37}
    dt{color:#a4b7a6}dd{margin:0}
    @media(max-width:760px){:host{padding:16px}.section-title{align-items:flex-start;flex-direction:column}.stats,.review-grid,.snapshot{grid-template-columns:1fr}.comparison{grid-template-columns:1fr}.heading{display:block}.fixture-banner{display:inline-block;margin-top:10px}}
  `],
})
export class DataOperationsComponent {
  tab: OperationsTab = 'sources';

  readonly sources = [
    { name: 'Fővárosi kulturális programok', url: 'fixture://budapest-culture', status: 'Jóváhagyott · fixture', method: 'ICS', schedule: 'Szüneteltetve', accessRights: 'Demo · nem ellenőrzött', extractionRights: 'Demo · nem ellenőrzött', storageRights: 'Demo · nem ellenőrzött', republicationRights: 'Demo · nem ellenőrzött', lastRun: 'Utolsó minta: 2026-12-18' },
    { name: 'Debreceni eseménynaptár', url: 'fixture://debrecen-events', status: 'Jogellenőrzés függőben', method: 'RSS', schedule: 'Nincs ütemezés', accessRights: 'Ellenőrizendő', extractionRights: 'Ellenőrizendő', storageRights: 'Ellenőrizendő', republicationRights: 'Ellenőrizendő', lastRun: 'Még nem futott' },
    { name: 'Múzeumi program feed', url: 'fixture://museum-programs', status: 'Felfüggesztett · fixture', method: 'JSON-LD / HTML', schedule: 'Letiltva', accessRights: 'Újraellenőrzendő', extractionRights: 'Újraellenőrzendő', storageRights: 'Újraellenőrzendő', republicationRights: 'Újraellenőrzendő', lastRun: 'Hiba: lejárt tesztadat' },
  ];

  readonly sourceRuns = [
    { id: 'FIX-RUN-104', source: 'Fővárosi kulturális programok', time: '2026-12-18 10:15 UTC · fixture', status: 'Sikeres minta', detail: '3 feldolgozott / 2 ellenőrzésre váró rekord. Valós hálózati kérés nem történt.' },
    { id: 'FIX-RUN-103', source: 'Múzeumi program feed', time: '2026-12-17 08:00 UTC · fixture', status: 'Sikertelen minta', detail: 'Példahiba: a forrás feltételei és a válasz formátuma újraellenőrzendő.' },
  ];

  readonly aiJobs = [
    { id: 'FIX-AI-018', name: 'Eseménymezők javaslata', mode: 'SubscriptionBatch · példa', status: 'Exportálás előtt', audit: 'Nem történt provider-hívás' },
    { id: 'FIX-AI-017', name: 'Lehetséges duplikátumok rangsorolása', mode: 'Local · példa', status: 'Ellenőrzésre vár', audit: 'Eredmény nem került publikálásra' },
  ];

  readonly moderationItems = [
    {
      kind: 'ESEMÉNY · FIXTURE',
      title: 'Városi nyári koncert',
      status: 'Duplikátum-gyanú',
      sourceEvidence: 'Fixture A: 2026-07-12, Fő tér, 19:00',
      normalizedEvidence: 'Fixture B: 2026-07-12, Fő tér, 19:00',
      context: 'Javasolt egyezés: 0,94 · emberi ellenőrzés szükséges. A duplikátum nincs feloldva.',
    },
    {
      kind: 'ESEMÉNY · FIXTURE',
      title: 'Példa fesztiválesemény',
      status: 'Lejárt · archivált',
      sourceEvidence: 'A forrásban lejárati jelzés szerepel; fixture tartalom.',
      normalizedEvidence: 'Lifecycle: expired · publikálásra nem jogosult.',
      context: 'Lejárat és lemondás külön kezelendő. Ez a példa nem módosít valós rekordot.',
    },
  ];
}
