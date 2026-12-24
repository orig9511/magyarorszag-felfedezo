import { Injectable } from "@angular/core";
import { HttpClient } from "@angular/common/http";
import { Observable, map } from "rxjs";
import { apiUrl } from "../config/api-base";

export interface Poi {
  id: string;
  name: string;
  description?: string | null;
  category: string;
  location?: { type: string; coordinates: [number, number] };
  countyId: string;
  address?: string;
  phone?: string;
  website?: string | null;
  imageUrl?: string;
  source?: string | null;
  sourceUrl?: string | null;
  sourceId?: string | null;
  sponsored: boolean;
  attribution?: string | null;
}

@Injectable({
  providedIn: "root",
})
export class POIService {
  private apiUrl = apiUrl("/api/v1/pois");

  constructor(private http: HttpClient) {}

  getPOIsByViewport(
    minLat: number,
    maxLat: number,
    minLng: number,
    maxLng: number,
    categories?: string[],
    countyId?: string,
    limit = 1000,
  ): Observable<Poi[]> {
    const params = new URLSearchParams({
      minLat: minLat.toString(),
      maxLat: maxLat.toString(),
      minLng: minLng.toString(),
      maxLng: maxLng.toString(),
      limit: limit.toString(),
    });

    if (categories && categories.length > 0) {
      params.append("categories", categories.join(","));
    }

    if (countyId) {
      params.append("countyId", countyId);
    }

    return this.http.get<{ items: Poi[] }>(`${this.apiUrl}/viewport?${params.toString()}`, { timeout: 12000 })
      .pipe(map(page => page.items));
  }

  getPOIById(id: string): Observable<Poi> {
    return this.http.get<Poi>(`${this.apiUrl}/${id}`);
  }
}
