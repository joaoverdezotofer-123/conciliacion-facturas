import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { BusinessUnit, LegacySystem } from '../models';

/** Consume los endpoints de sistemas legados y unidades de negocio (selección en cascada). */
@Injectable({ providedIn: 'root' })
export class LegacySystemService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/legacy-systems`;

  getAll(): Observable<LegacySystem[]> {
    return this.http.get<LegacySystem[]>(this.baseUrl);
  }

  getBusinessUnits(legacySystemCode: string): Observable<BusinessUnit[]> {
    return this.http.get<BusinessUnit[]>(`${this.baseUrl}/${encodeURIComponent(legacySystemCode)}/business-units`);
  }
}
