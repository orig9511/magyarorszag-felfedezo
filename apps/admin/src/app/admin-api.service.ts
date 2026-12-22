import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { adminApiUrl } from './runtime-config';

export interface AdminSession {
  userId: string;
  roles: string[];
}

export interface DataSourceSummary {
  id: string;
  name: string;
  originHost: string;
  adapterType: string;
  accessMethod: string;
  approvalStatus: string;
  enabled: boolean;
  requestBudget: number;
  monthlyCostCap: number;
  owner: string;
  legalBasis: string | null;
  licenseUrl: string | null;
  attribution: string | null;
  robotsPolicy: string | null;
  reviewedAt: string | null;
}

export interface ScrapeRunSummary {
  id: string;
  sourceId: string;
  startedAt: string;
  completedAt: string | null;
  status: string;
  fetched: number;
  parsed: number;
  accepted: number;
  quarantined: number;
  deduped: number;
  errorCode: string | null;
  costEstimate: number;
}

export interface DataSourcePolicy {
  adapterType: string;
  accessMethod: string;
  legalBasis: string;
  licenseUrl: string;
  attribution: string;
  robotsPolicy: string;
  requestBudget: number;
  monthlyCostCap: number;
  owner: string;
}

interface LoginResult {
  twoFactorRequired?: boolean;
  mfaSetupRequired?: boolean;
}

interface AntiforgeryResponse {
  requestToken: string;
}

interface AuthenticatorSetup {
  sharedKey: string;
  authenticatorUri: string;
}

interface RecoveryCodes {
  recoveryCodes: string[];
}

@Injectable({ providedIn: 'root' })
export class AdminApiService {
  private readonly http = inject(HttpClient);

  async login(email: string, password: string): Promise<LoginResult> {
    return this.mutate<LoginResult>('POST', '/api/admin/auth/login', { email, password });
  }

  async verifyTotp(code: string): Promise<void> {
    await this.mutate<void>('POST', '/api/admin/auth/totp', { code });
  }

  async verifyRecoveryCode(code: string): Promise<void> {
    await this.mutate<void>('POST', '/api/admin/auth/recovery', { code });
  }

  async setupMfa(): Promise<AuthenticatorSetup> {
    return this.mutate<AuthenticatorSetup>('POST', '/api/admin/auth/mfa/setup', {});
  }

  async enableMfa(code: string): Promise<string[]> {
    const result = await this.mutate<RecoveryCodes>('POST', '/api/admin/auth/mfa/enable', { code });
    return result.recoveryCodes;
  }

  async logout(): Promise<void> {
    await this.mutate<void>('POST', '/api/admin/auth/logout', {});
  }

  session(): Promise<AdminSession> {
    return this.get<AdminSession>('/api/admin/session');
  }

  sources(): Promise<DataSourceSummary[]> {
    return this.get<DataSourceSummary[]>('/api/admin/sources');
  }

  runs(filters: Record<string, string>): Promise<ScrapeRunSummary[]> {
    const params = new HttpParams({ fromObject: filters });
    return firstValueFrom(this.http.get<ScrapeRunSummary[]>(adminApiUrl('/api/admin/runs'), {
      params,
      withCredentials: true,
    }));
  }

  updateSourcePolicy(sourceId: string, policy: DataSourcePolicy): Promise<void> {
    return this.mutate<void>('PUT', `/api/admin/sources/${sourceId}/policy`, policy);
  }

  approveSource(sourceId: string): Promise<void> {
    return this.mutate<void>('POST', `/api/admin/sources/${sourceId}/approve`, {});
  }

  rejectSource(sourceId: string, reasonCode: string): Promise<void> {
    return this.mutate<void>('POST', `/api/admin/sources/${sourceId}/reject`, { reasonCode });
  }

  setSourceEnabled(sourceId: string, enabled: boolean): Promise<void> {
    return this.mutate<void>('PUT', `/api/admin/sources/${sourceId}/enabled`, { enabled });
  }

  private get<T>(path: string): Promise<T> {
    return firstValueFrom(this.http.get<T>(adminApiUrl(path), { withCredentials: true }));
  }

  private async mutate<T>(method: string, path: string, body: unknown): Promise<T> {
    const antiforgery = await this.get<AntiforgeryResponse>('/api/admin/auth/antiforgery');
    const headers = new HttpHeaders({ 'X-Momap-CSRF': antiforgery.requestToken });
    return firstValueFrom(this.http.request<T>(method, adminApiUrl(path), {
      body,
      headers,
      withCredentials: true,
    }));
  }

}
