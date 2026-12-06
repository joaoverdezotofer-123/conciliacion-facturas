import { Component, OnInit, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { LucideSearch, LucideDownload, LucideFileSearch } from '@lucide/angular';
import { InvoiceService } from '../../../core/services/invoice.service';
import { LegacySystemService } from '../../../core/services/legacy-system.service';
import { BusinessUnit, INVOICE_FINAL_STATUS_LABELS, InvoiceSummary, LegacySystem } from '../../../core/models';
import { StatusBadgeComponent } from '../../../shared/components/status-badge.component';

/**
 * Pantalla de búsqueda de facturas. Sistema origen, unidad de negocio y rango de fechas
 * son obligatorios (regla de negocio: el universo de facturas es el sistema legado,
 * delimitado por la unidad de negocio). La unidad de negocio depende en cascada del
 * sistema legado seleccionado.
 */
@Component({
  selector: 'app-invoice-search',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe, StatusBadgeComponent, LucideSearch, LucideDownload, LucideFileSearch],
  template: `
    <h1 class="page-title">Facturas</h1>
    <p class="page-subtitle">
      Consultar el universo de facturas del sistema legado seleccionado, para la unidad de negocio y rango de fechas indicados.
    </p>

    <form class="card" [formGroup]="form" (ngSubmit)="search()">
      <div class="form-grid">
        <div class="form-field">
          <label for="legacySystemCode">Sistema origen *</label>
          <select id="legacySystemCode" formControlName="legacySystemCode" (change)="onLegacySystemChange()">
            <option value="">Seleccione...</option>
            @for (system of legacySystems(); track system.code) {
              <option [value]="system.code">{{ system.displayName }}</option>
            }
          </select>
        </div>
        <div class="form-field">
          <label for="businessUnitCode">Unidad de negocio *</label>
          <select id="businessUnitCode" formControlName="businessUnitCode" [disabled]="businessUnits().length === 0">
            <option value="">Seleccione...</option>
            @for (bu of businessUnits(); track bu.code) {
              <option [value]="bu.code">{{ bu.displayName }}</option>
            }
          </select>
        </div>
        <div class="form-field">
          <label for="dateFrom">Fecha desde *</label>
          <input id="dateFrom" type="date" formControlName="dateFrom" />
        </div>
        <div class="form-field">
          <label for="dateTo">Fecha hasta *</label>
          <input id="dateTo" type="date" formControlName="dateTo" />
        </div>
        <div class="form-field">
          <label for="status">Estado final</label>
          <select id="status" formControlName="status">
            <option value="">Todos</option>
            @for (opt of statusOptions; track opt.value) {
              <option [value]="opt.value">{{ opt.label }}</option>
            }
          </select>
        </div>
      </div>

      @if (validationMessage()) {
        <p class="form-error">{{ validationMessage() }}</p>
      }

      <div class="form-actions">
        <button type="submit" class="btn btn-primary">
          <svg lucideSearch aria-hidden="true"></svg>
          Consultar
        </button>
        <button type="button" class="btn" [disabled]="form.invalid || loading() || exporting()" (click)="exportExcel()">
          <svg lucideDownload aria-hidden="true"></svg>
          {{ exporting() ? 'Descargando...' : 'Descargar Excel' }}
        </button>
      </div>
    </form>

    @if (exporting()) {
      <div class="export-overlay" role="alert" aria-live="assertive">
        <div class="export-overlay-box">
          <span class="export-spinner" aria-hidden="true"></span>
          <p>Generando y descargando el archivo Excel...</p>
          <p class="export-overlay-hint">Esto puede tardar varios minutos según el rango de fechas y la unidad de negocio seleccionada. Por favor no cierre ni recargue la página.</p>
        </div>
      </div>
    }

    <div class="card">
      @if (loading()) {
        <p class="empty-state">Buscando...</p>
      } @else if (!searched()) {
        <p class="empty-state">Complete los filtros obligatorios y presione "Consultar".</p>
      } @else if (results().length === 0) {
        <p class="empty-state">No se encontraron facturas con los filtros aplicados.</p>
      } @else {
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>Documento</th><th>Tipo</th><th>Unidad</th>
                <th>Fecha</th><th>Monto Legado</th><th>STG</th><th>Estado STG</th><th>ERP</th>
                <th>TRX ERP</th><th>Monto ERP</th><th>Estado</th><th>Error</th><th>Acciones</th>
              </tr>
            </thead>
            <tbody>
              @for (item of results(); track item.legacySystemCode + item.businessUnitCode + item.documentNumber) {
                <tr>
                  <td>{{ item.documentNumber }}</td>
                  <td>{{ item.transactionType }}</td>
                  <td>
                    {{ item.businessUnitName }}
                    <br /><small class="muted">Código: {{ item.businessUnitCode }}</small>
                  </td>
                  <td>{{ item.transactionDate }}</td>
                  <td>{{ item.legacyAmount | number: '1.2-2' }}</td>
                  <td>{{ item.isExtractedToStg ? 'Extraída' : 'No extraída' }}</td>
                  <td>{{ item.stgStatusRaw ?? '-' }}</td>
                  <td>{{ item.existsInErp ? 'Sí' : 'No' }}</td>
                  <td>{{ item.erpTransactionNumber ?? '-' }}</td>
                  <td>{{ item.erpAmount != null ? (item.erpAmount | number: '1.2-2') : '-' }}</td>
                  <td><app-status-badge [status]="item.finalStatus" /></td>
                  <td>{{ errorPreview(item) }}</td>
                  <td>
                    <a class="btn" [routerLink]="['detalle', item.legacySystemCode, item.businessUnitCode, item.documentNumber]"
                       [queryParams]="{ transactionType: item.transactionType, transactionDate: item.transactionDate }">
                      <svg lucideFileSearch aria-hidden="true"></svg>
                      Ver detalle
                    </a>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <div class="pagination">
          <span class="muted">
            Mostrando {{ (page() - 1) * pageSize + 1 }}–{{ (page() - 1) * pageSize + results().length }} de {{ totalCount() }}
          </span>
          <div class="pagination-actions">
            <button type="button" class="btn" [disabled]="page() <= 1 || loading()" (click)="goToPage(page() - 1)">Anterior</button>
            <span class="muted">Página {{ page() }} de {{ totalPages() }}</span>
            <button type="button" class="btn" [disabled]="page() >= totalPages() || loading()" (click)="goToPage(page() + 1)">Siguiente</button>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .muted { color: var(--color-text-subtle); }
    .form-error {
      color: var(--color-error); background: var(--color-error-bg); border-radius: var(--radius-sm);
      padding: 0.5rem 0.7rem; font-size: 0.8125rem; margin: 0 0 0.85rem;
    }
    .form-actions { display: flex; gap: 0.6rem; }
    .pagination { display: flex; justify-content: space-between; align-items: center; margin-top: 0.85rem; flex-wrap: wrap; gap: 0.6rem; }
    .pagination-actions { display: flex; align-items: center; gap: 0.6rem; }
    .export-overlay {
      position: fixed; inset: 0; background: rgba(0, 0, 0, 0.45);
      display: flex; align-items: center; justify-content: center; z-index: 1000;
    }
    .export-overlay-box {
      background: var(--color-surface, #fff); border-radius: var(--radius-md, 8px);
      padding: 1.75rem 2rem; max-width: 360px; text-align: center; box-shadow: 0 10px 30px rgba(0,0,0,0.25);
    }
    .export-overlay-box p { margin: 0.6rem 0 0; }
    .export-overlay-hint { font-size: 0.8125rem; color: var(--color-text-subtle); }
    .export-spinner {
      display: inline-block; width: 2.25rem; height: 2.25rem; border-radius: 50%;
      border: 3px solid var(--color-border, #ccc); border-top-color: var(--color-primary, #2563eb);
      animation: export-spin 0.8s linear infinite;
    }
    @keyframes export-spin { to { transform: rotate(360deg); } }
  `]
})
export class InvoiceSearchComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly invoiceService = inject(InvoiceService);
  private readonly legacySystemService = inject(LegacySystemService);

  protected readonly legacySystems = signal<LegacySystem[]>([]);
  protected readonly businessUnits = signal<BusinessUnit[]>([]);
  protected readonly results = signal<InvoiceSummary[]>([]);
  protected readonly loading = signal(false);
  protected readonly exporting = signal(false);
  protected readonly searched = signal(false);
  protected readonly validationMessage = signal<string | null>(null);

  protected readonly page = signal(1);
  protected readonly pageSize = 25;
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(0);

  protected readonly statusOptions = Object.entries(INVOICE_FINAL_STATUS_LABELS).map(([value, label]) => ({ value, label }));

  protected readonly form = this.fb.nonNullable.group({
    legacySystemCode: [''],
    businessUnitCode: [''],
    dateFrom: [''],
    dateTo: [''],
    status: ['']
  });

  ngOnInit(): void {
    this.legacySystemService.getAll().subscribe(data => this.legacySystems.set(data));
  }

  /** Al cambiar el sistema legado se limpia la unidad seleccionada y se vuelve a consultar (regla sección 28). */
  protected onLegacySystemChange(): void {
    const code = this.form.controls.legacySystemCode.value;
    this.form.controls.businessUnitCode.setValue('');
    this.businessUnits.set([]);

    if (!code) {
      return;
    }

    this.legacySystemService.getBusinessUnits(code).subscribe(data => this.businessUnits.set(data));
  }

  /** Búsqueda desde el formulario (botón "Consultar"): siempre reinicia a la página 1. */
  protected search(): void {
    if (!this.validateForm()) {
      return;
    }
    this.page.set(1);
    this.runSearch();
  }

  /** Navegación de página (paginación): reutiliza los mismos filtros, solo cambia `page`. */
  protected goToPage(target: number): void {
    if (target < 1 || target > this.totalPages() || target === this.page()) {
      return;
    }
    this.page.set(target);
    this.runSearch();
  }

  private validateForm(): boolean {
    const values = this.form.getRawValue();
    if (!values.legacySystemCode || !values.businessUnitCode || !values.dateFrom || !values.dateTo) {
      this.validationMessage.set('Sistema origen, unidad de negocio, fecha desde y fecha hasta son obligatorios.');
      return false;
    }
    this.validationMessage.set(null);
    return true;
  }

  private runSearch(): void {
    const values = this.form.getRawValue();

    this.loading.set(true);
    this.searched.set(true);

    this.invoiceService.search({
      legacySystemCode: values.legacySystemCode,
      businessUnitCode: values.businessUnitCode,
      dateFrom: values.dateFrom,
      dateTo: values.dateTo,
      status: (values.status as InvoiceSummary['finalStatus']) || undefined,
      page: this.page(),
      pageSize: this.pageSize
    }).subscribe({
      next: result => {
        this.results.set(result.items);
        this.totalCount.set(result.totalCount);
        this.totalPages.set(result.totalPages);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => { this.loading.set(false); this.validationMessage.set(this.extractErrorMessage(err)); }
    });
  }

  protected exportExcel(): void {
    const values = this.form.getRawValue();
    if (!values.legacySystemCode || !values.businessUnitCode || !values.dateFrom || !values.dateTo) {
      this.validationMessage.set('Sistema origen, unidad de negocio, fecha desde y fecha hasta son obligatorios.');
      return;
    }

    this.validationMessage.set(null);
    this.exporting.set(true);

    this.invoiceService.export({
      legacySystemCode: values.legacySystemCode,
      businessUnitCode: values.businessUnitCode,
      dateFrom: values.dateFrom,
      dateTo: values.dateTo,
      status: (values.status as InvoiceSummary['finalStatus']) || undefined
    }).subscribe({
      next: blob => {
        const url = window.URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `Conciliacion_Facturas_${new Date().toISOString().slice(0, 10).replace(/-/g, '')}.xlsx`;
        a.click();
        window.URL.revokeObjectURL(url);
        this.exporting.set(false);
      },
      error: (err: HttpErrorResponse) => { this.exporting.set(false); this.handleBlobError(err); }
    });
  }

  /**
   * Extrae el mensaje legible del `ProblemDetails` (RFC 7807) devuelto por el backend
   * (por ejemplo, "El rango de fechas no puede superar los 31 días.") en vez de mostrar
   * un mensaje genérico de error.
   */
  private extractErrorMessage(err: HttpErrorResponse, fallback = 'Ocurrió un error al consultar las facturas. Intenta nuevamente.'): string {
    const detail = (err.error as { detail?: string; title?: string } | null)?.detail
      ?? (err.error as { detail?: string; title?: string } | null)?.title;
    return detail ?? fallback;
  }

  /** Igual que {@link extractErrorMessage}, pero para respuestas `blob` (export a Excel), donde el body de error llega como Blob. */
  private handleBlobError(err: HttpErrorResponse): void {
    if (err.error instanceof Blob) {
      err.error.text().then(text => {
        try {
          const parsed = JSON.parse(text) as { detail?: string; title?: string };
          this.validationMessage.set(parsed.detail ?? parsed.title ?? 'Ocurrió un error al exportar las facturas.');
        } catch {
          this.validationMessage.set('Ocurrió un error al exportar las facturas.');
        }
      });
      return;
    }
    this.validationMessage.set(this.extractErrorMessage(err, 'Ocurrió un error al exportar las facturas.'));
  }

  protected errorPreview(item: InvoiceSummary): string {
    if (!item.hasError || !item.errorMessage) {
      return 'N/D';
    }
    return item.errorMessage.length > 120 ? `${item.errorMessage.slice(0, 120)}...` : item.errorMessage;
  }
}
