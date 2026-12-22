import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AdminApiService } from './admin-api.service';

type LoginStage = 'password' | 'totp' | 'setup' | 'recovery' | 'recovery-input';

@Component({
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <main class="login-page">
      <section class="login-card" aria-labelledby="login-title">
        <p class="eyebrow">MOMAP / BIZTONSÁGOS ADMIN</p>
        <h1 id="login-title">{{ stage() === 'password' ? 'Bejelentkezés' : stage() === 'setup' ? 'Kétlépcsős védelem' : 'Hitelesítés' }}</h1>
        @if (stage() === 'password') {
          <form (ngSubmit)="submitPassword()">
            <label for="email">E-mail-cím</label>
            <input id="email" name="email" type="email" autocomplete="username" required [(ngModel)]="email">
            <label for="password">Jelszó</label>
            <input id="password" name="password" type="password" autocomplete="current-password" required [(ngModel)]="password">
            <button type="submit" [disabled]="busy()">Tovább</button>
          </form>
        } @else {
          @if (stage() === 'setup') {
            <p>Olvasd be az URI-t hitelesítő alkalmazással, vagy add meg kézzel a kulcsot.</p>
            <a class="uri" [href]="authenticatorUri()">{{ authenticatorUri() }}</a>
            <code class="shared-key">{{ sharedKey() }}</code>
            } @else if (stage() === 'totp') {
            <p>Add meg a hitelesítő alkalmazás aktuális, hatjegyű kódját.</p>
              <button type="button" class="secondary" (click)="stage.set('recovery-input')">Helyreállítási kód használata</button>
            } @else if (stage() === 'recovery-input') {
              <p>Add meg egy egyszer használható helyreállítási kódot.</p>
          }
            @if (stage() === 'totp' || stage() === 'recovery-input') {
            <form (ngSubmit)="submitCode()">
            <label for="code">Hitelesítő kód</label>
            <input id="code" name="code" inputmode="numeric" autocomplete="one-time-code" pattern="[0-9 ]{6,8}" required [(ngModel)]="code">
            <button type="submit" [disabled]="busy()">Ellenőrzés</button>
          </form>
            }
        }
        @if (stage() === 'recovery') {
          <p>Mentsd el ezeket a helyreállítási kódokat. Egy kód egyszer használható.</p>
          <ul class="recovery-codes">
            @for (code of recoveryCodes(); track code) { <li><code>{{ code }}</code></li> }
          </ul>
          <button type="button" (click)="continueAfterMfa()">Tovább az adminfelületre</button>
        }
        @if (error()) {
          <p class="error" role="alert">{{ error() }}</p>
        }
        <p class="security-note">Az adminisztrátori hozzáféréshez kétlépcsős hitelesítés szükséges.</p>
      <a routerLink="/fixtures">Bemutató megnyitása mintaadatokkal</a>
      </section>
    </main>
  `,
})
export class LoginComponent {
  private readonly api = inject(AdminApiService);
  private readonly router = inject(Router);
  readonly stage = signal<LoginStage>('password');
  readonly busy = signal(false);
  readonly error = signal('');
  readonly sharedKey = signal('');
  readonly authenticatorUri = signal('');
  readonly recoveryCodes = signal<string[]>([]);
  email = '';
  password = '';
  code = '';

  async submitPassword(): Promise<void> {
    this.busy.set(true);
    this.error.set('');
    try {
      const result = await this.api.login(this.email.trim(), this.password);
      if (result.twoFactorRequired) {
        this.stage.set('totp');
      } else if (result.mfaSetupRequired) {
        const setup = await this.api.setupMfa();
        this.sharedKey.set(setup.sharedKey);
        this.authenticatorUri.set(setup.authenticatorUri);
        this.stage.set('setup');
      } else {
        await this.router.navigateByUrl('/dashboard');
      }
    } catch (error) {
      this.error.set(error instanceof HttpErrorResponse && error.status === 404
        ? 'Az adminisztrátori hitelesítés jelenleg nem érhető el.'
        : 'A bejelentkezés nem sikerült. Ellenőrizd az adatokat, vagy próbáld később.');
    } finally {
      this.password = '';
      this.busy.set(false);
    }
  }

  async submitCode(): Promise<void> {
    this.busy.set(true);
    this.error.set('');
    try {
      if (this.stage() === 'setup') {
        this.recoveryCodes.set(await this.api.enableMfa(this.code));
        this.stage.set('recovery');
      } else if (this.stage() === 'recovery-input') {
        await this.api.verifyRecoveryCode(this.code);
        await this.continueAfterMfa();
      } else {
        await this.api.verifyTotp(this.code);
        await this.continueAfterMfa();
      }
    } catch {
      this.error.set('A kód érvénytelen vagy lejárt. Kérj új kódot, majd próbáld ismét.');
    } finally {
      this.code = '';
      this.busy.set(false);
    }
  }

  async continueAfterMfa(): Promise<void> {
    await this.router.navigateByUrl('/dashboard');
  }
}
