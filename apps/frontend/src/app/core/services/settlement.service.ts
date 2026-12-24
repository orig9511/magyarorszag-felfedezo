import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { map } from 'rxjs';
import { apiUrl } from '../config/api-base';
import type { DiscoveryLocation } from './discovery.model';

interface Settlement {
  id: string;
  name: string;
  centroid: DiscoveryLocation;
}

@Injectable({ providedIn: 'root' })
export class SettlementService {
  constructor(private readonly http: HttpClient) {}

  search(q: string) {
    return this.http.get<{ items: Settlement[] }>(apiUrl('/api/v1/settlements'), {
      params: { q, limit: 12 }, timeout: 12000,
    }).pipe(map(page => page.items));
  }
}
