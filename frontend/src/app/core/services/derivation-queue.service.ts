import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  BulkAreaDerivationItem,
  BulkAreaDerivationResult,
  DerivationQueue,
  DerivationQueueFilter
} from '../models';

/**
 * Bandeja de derivación: consulta las facturas con error ya clasificadas y registra las decisiones
 * en lote. Conserva la última consulta mientras dure la sesión para que, al entrar al detalle de
 * una factura y volver, la bandeja no se vuelva a cargar desde cero.
 */
@Injectable({ providedIn: 'root' })
export class DerivationQueueService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/derivation-queue`;

  /** Último filtro y resultado consultados (estado de la pantalla entre navegaciones). */
  readonly lastFilter = signal<DerivationQueueFilter | null>(null);
  readonly lastResult = signal<DerivationQueue | null>(null);

  getQueue(filter: DerivationQueueFilter): Observable<DerivationQueue> {
    const params = new HttpParams()
      .set('legacySystemCode', filter.legacySystemCode)
      .set('businessUnitCode', filter.businessUnitCode)
      .set('dateFrom', filter.dateFrom)
      .set('dateTo', filter.dateTo);
    return this.http.get<DerivationQueue>(this.baseUrl, { params });
  }

  saveDecisions(items: BulkAreaDerivationItem[]): Observable<BulkAreaDerivationResult[]> {
    return this.http.post<BulkAreaDerivationResult[]>(`${this.baseUrl}/decisions`, items);
  }
}
