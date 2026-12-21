import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AdminApiService } from './admin-api.service';

@Component({
  standalone: true,
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  template: `
    <div class="shell">
      <header class="topbar">
        <a class="brand" routerLink="/dashboard" aria-label="Momap admin kezdőlap">MOMAP <span>ADMIN</span></a>
        <button type="button" class="quiet-button" (click)="logout()" [disabled]="busy()">
          Kijelentkezés
        </button>
      </header>
      <div class="layout">
        <nav class="sidebar" aria-label="Adminisztráció">
          <a routerLink="/dashboard" routerLinkActive="active">Áttekintés</a>
          <a routerLink="/sources" routerLinkActive="active">Adatforrások</a>
          <a routerLink="/runs" routerLinkActive="active">Futtatások</a>
        </nav>
        <main class="content">
          <router-outlet />
        </main>
      </div>
    </div>
  `,
})
export class AdminShellComponent {
  private readonly api = inject(AdminApiService);
  private readonly router = inject(Router);
  readonly busy = signal(false);

  async logout(): Promise<void> {
    this.busy.set(true);
    try {
      await this.api.logout();
    } finally {
      this.busy.set(false);
      await this.router.navigateByUrl('/login');
    }
  }
}
