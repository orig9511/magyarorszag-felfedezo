import { CommonModule } from '@angular/common';
import { Component, ChangeDetectionStrategy } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { ConsentService } from '../../core/privacy/consent.service';
@Component({
    selector: 'app-consent-banner', imports: [CommonModule, RouterLink, FormsModule],
    template: `
 <section *ngIf="!consent.decided || settingsOpen" class="consent" role="region" aria-labelledby="consent-title">
  <div class="copy"><h2 id="consent-title">Adatvédelem és sütik</h2>
   <p>Az oldal működéséhez szükséges helyi tárolást használhatunk. Az analitikai és hirdetési célú technológiák jelenleg nincsenek bekapcsolva. A későbbi opcionális funkciókhoz külön hozzájárulást kérünk.</p>
   <a routerLink="/adatvedelem">Adatkezelési tájékoztató</a> · <a routerLink="/sutik">Sütikezelés</a>
  </div>
  <div class="controls" *ngIf="!settingsOpen">
   <button type="button" (click)="choose(false,false)">Elutasítom</button>
   <button type="button" (click)="settingsOpen=true">Beállítások</button>
   <button type="button" class="primary" (click)="choose(true,true)">Elfogadom</button>
  </div>
  <div class="controls" *ngIf="settingsOpen">
   <label><input type="checkbox" checked disabled/> Szükséges (mindig aktív)</label>
   <label><input type="checkbox" [(ngModel)]="analytics"/> Analitika</label>
   <label><input type="checkbox" [(ngModel)]="marketing"/> Hirdetés</label>
   <button type="button" class="primary" (click)="choose(analytics,marketing)">Mentés</button>
  </div>
 </section>
 <button *ngIf="consent.decided && !settingsOpen" class="privacy-trigger" type="button" (click)="openSettings()">Sütibeállítások</button>
 `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
 .consent{position:fixed;bottom:16px;left:16px;right:16px;z-index:9999;max-width:950px;margin:auto;background:#17251c;border:1px solid #5a735f;border-radius:14px;box-shadow:0 18px 70px #0009;color:#f4f7f2;padding:18px;display:flex;gap:20px;align-items:center;font-family:inherit}
 .copy{flex:1}.copy h2{font-size:1rem;margin:0}.copy p{font-size:.85rem;line-height:1.5;margin:6px 0;color:#d0ded0}.copy a{color:#c5e9bd;font-size:.83rem}
 .controls{display:flex;gap:8px;flex-wrap:wrap;align-items:center}.controls button{cursor:pointer;border:1px solid #66836b;background:#283b2d;color:white;border-radius:8px;padding:10px 12px}.controls .primary{background:#c3eeb8;color:#142019}
 .controls label{font-size:.83rem;white-space:nowrap}.privacy-trigger{position:fixed;bottom:8px;left:8px;z-index:9998;border:1px solid #66836b;background:#17251c;color:#e6f0e4;padding:7px 10px;border-radius:8px;font-size:.72rem;cursor:pointer}
 .consent button:focus-visible,.consent a:focus-visible,.consent input:focus-visible,.privacy-trigger:focus-visible{outline:3px solid #c6f05a;outline-offset:3px}
 @media(max-width:720px){.consent{display:block;bottom:calc(6.6rem + env(safe-area-inset-bottom));left:8px;right:8px;max-height:60vh;overflow-y:auto;overscroll-behavior:contain;padding:14px}.controls{margin-top:12px}.controls button{flex:1;min-height:44px}.privacy-trigger{bottom:calc(6.6rem + env(safe-area-inset-bottom));font-size:.65rem}}
 `]
})
export class ConsentBannerComponent {
 settingsOpen=false;analytics=false;marketing=false;
 constructor(public readonly consent:ConsentService){}
 openSettings(){this.analytics=this.consent.analyticsAllowed;this.marketing=this.consent.marketingAllowed;this.settingsOpen=true;}
 choose(analytics:boolean,marketing:boolean){this.consent.save(analytics,marketing);this.settingsOpen=false;}
}
