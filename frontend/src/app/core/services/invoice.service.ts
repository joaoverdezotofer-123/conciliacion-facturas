import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  AreaDerivation,
  AreaDerivationRequest,
  AreaOption,
  DiagnosticResult,
  IntelligentDiagnosticFeedback,
  IntelligentErrorPrediction,
  InvoiceSearchFilter,
  InvoiceSummary,
  InvoiceTrace,
  PagedResult,
  ReconciliationResult
} from '../models';

/**
 * Consume los endpoints de facturas: búsqueda, trazabilidad, conciliación,
 * diagnóstico y exportación a Excel.
 */
@Injectable({ providedIn: 'root' })
export class InvoiceService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/invoices`;

  search(filter: InvoiceSearchFilter): Observable<PagedResult<InvoiceSummary>> {
    return this.http.get<PagedResult<InvoiceSummary>>(this.baseUrl, { params: this.toParams(filter) });
  }

  getTrace(
    legacySystemCode: string,
    businessUnitCode: string,
    documentNumber: string,
    transactionType?: string,
    transactionDate?: string
  ): Observable<InvoiceTrace> {
    return this.http.get<InvoiceTrace>(
      `${this.baseUrl}/${this.key(legacySystemCode, businessUnitCode, documentNumber)}/trace`,
      { params: this.hintParams(transactionType, transactionDate) }
    );
  }

  getReconciliation(
    legacySystemCode: string,
    businessUnitCode: string,
    documentNumber: string,
    transactionType?: string,
    transactionDate?: string
  ): Observable<ReconciliationResult> {
    return this.http.get<ReconciliationResult>(
      `${this.baseUrl}/${this.key(legacySystemCode, businessUnitCode, documentNumber)}/reconciliation`,
      { params: this.hintParams(transactionType, transactionDate) }
    );
  }

  getDiagnostic(
    legacySystemCode: string,
    businessUnitCode: string,
    documentNumber: string,
    transactionType?: string,
    transactionDate?: string
  ): Observable<DiagnosticResult> {
    return this.http.get<DiagnosticResult>(
      `${this.baseUrl}/${this.key(legacySystemCode, businessUnitCode, documentNumber)}/diagnostic`,
      { params: this.hintParams(transactionType, transactionDate) }
    );
  }

  getIntelligentDiagnostic(
    legacySystemCode: string,
    businessUnitCode: string,
    documentNumber: string,
    transactionType?: string,
    transactionDate?: string
  ): Observable<IntelligentErrorPrediction> {
    return this.http.get<IntelligentErrorPrediction>(
      `${this.baseUrl}/${this.key(legacySystemCode, businessUnitCode, documentNumber)}/intelligent-diagnostic`,
      { params: this.hintParams(transactionType, transactionDate) }
    );
  }

  sendIntelligentFeedback(
    legacySystemCode: string,
    businessUnitCode: string,
    documentNumber: string,
    feedback: IntelligentDiagnosticFeedback
  ): Observable<{ success: boolean; message: string }> {
    return this.http.post<{ success: boolean; message: string }>(
      `${this.baseUrl}/${this.key(legacySystemCode, businessUnitCode, documentNumber)}/intelligent-diagnostic/feedback`,
      feedback
    );
  }

  /** Áreas activas del catálogo paramétrico a las que se puede derivar un error. */
  getAreaOptions(): Observable<AreaOption[]> {
    return this.http.get<AreaOption[]>(`${environment.apiBaseUrl}/error-areas`);
  }

  /** Decisión de derivación vigente; null si la factura aún no fue derivada (204). */
  getAreaDerivation(
    legacySystemCode: string,
    businessUnitCode: string,
    documentNumber: string
  ): Observable<AreaDerivation | null> {
    return this.http.get<AreaDerivation | null>(
      `${this.baseUrl}/${this.key(legacySystemCode, businessUnitCode, documentNumber)}/area-derivation`
    );
  }

  saveAreaDerivation(
    legacySystemCode: string,
    businessUnitCode: string,
    documentNumber: string,
    request: AreaDerivationRequest
  ): Observable<AreaDerivation> {
    return this.http.post<AreaDerivation>(
      `${this.baseUrl}/${this.key(legacySystemCode, businessUnitCode, documentNumber)}/area-derivation`,
      request
    );
  }

  export(filter: InvoiceSearchFilter): Observable<Blob> {
    return this.http.get(`${this.baseUrl}/export`, { params: this.toParams(filter), responseType: 'blob' });
  }

  private key(legacySystemCode: string, businessUnitCode: string, documentNumber: string): string {
    return `${encodeURIComponent(legacySystemCode)}/${encodeURIComponent(businessUnitCode)}/${encodeURIComponent(documentNumber)}`;
  }

  /**
   * Parámetros opcionales de "fast path": cuando ya se conoce el tipo de transacción y/o la fecha
   * de transacción de la factura (p. ej. porque viene de una fila ya cargada en la búsqueda), se
   * envían para que el backend acote la consulta al legado a una ventana de pocos días en vez de
   * escanear 365 días (ver TransactionDateHint / HintWindowDays en el backend).
   */
  private hintParams(transactionType?: string, transactionDate?: string): HttpParams {
    let params = new HttpParams();
    if (transactionType) { params = params.set('transactionType', transactionType); }
    if (transactionDate) { params = params.set('transactionDate', transactionDate); }
    return params;
  }

  private toParams(filter: InvoiceSearchFilter): HttpParams {
    let params = new HttpParams();
    Object.entries(filter).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, value as string);
      }
    });
    return params;
  }
}
