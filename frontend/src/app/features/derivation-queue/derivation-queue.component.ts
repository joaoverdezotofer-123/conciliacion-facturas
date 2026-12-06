import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { LucideSearch, LucideCircleCheck, LucideArrowLeftRight, LucideAlertTriangle } from '@lucide/angular';
import { AuthService } from '../../core/auth/auth.service';
import { InvoiceService } from '../../core/services/invoice.service';
import { LegacySystemService } from '../../core/services/legacy-system.service';
import { DerivationQueueService } from '../../core/services/derivation-queue.service';
import {
  AreaOption,
  BulkAreaDerivationItem,
  BusinessUnit,
  DerivationQueue,
  DerivationQueueItem,
  DerivationQueueSummary,
  LegacySystem
} from '../../core/models';

type StatusFilter = 'pending' | 'decided' | 'all';

/** Valor enviado como "área sugerida" cuando el modelo no pudo sugerir una. */
const NO_SUGGESTION = 'Sin sugerencia del modelo';

/**
 * Bandeja de derivación asistida: lista las facturas con error de integración del rango consultado,
 * cada una con la categoría predicha por el ML y el área sugerida por la matriz paramétrica. El
 * usuario confirma (individualmente o en lote) o reasigna el área sin entrar al detalle de cada factura.
 */
@Component({
  selector: 'app-derivation-queue',
  standalone: true,
  imports: [
    ReactiveFormsModule, FormsModule, RouterLink, DatePipe, DecimalPipe, PercentPipe,
    LucideSearch, LucideCircleCheck, LucideArrowLeftRight, LucideAlertTriangle
  ],
  template: `
    <h1 class="page-title">Bandeja de derivación</h1>
    <p class="page-subtitle">
      Facturas con error de integración clasificadas por el modelo de Machine Learning. Confirme el área sugerida o reasígnela a la que corresponda.
    </p>

    <form class="card" [formGroup]="form" (ngSubmit)="load()">
      <div class="form-grid">
        <div class="form-field">
          <label for="dq-legacy">Sistema origen *</label>
          <select id="dq-legacy" formControlName="legacySystemCode" (change)="onLegacySystemChange()">
            <option value="">Seleccione...</option>
            @for (system of legacySystems(); track system.code) {
              <option [value]="system.code">{{ system.displayName }}</option>
            }
          </select>
        </div>
        <div class="form-field">
          <label for="dq-bu">Unidad de negocio *</label>
          <select id="dq-bu" formControlName="businessUnitCode">
            <option value="">Seleccione...</option>
            @for (bu of businessUnits(); track bu.code) {
              <option [value]="bu.code">{{ bu.displayName }}</option>
            }
          </select>
        </div>
        <div class="form-field">
          <label for="dq-from">Fecha desde *</label>
          <input id="dq-from" type="date" formControlName="dateFrom" />
        </div>
        <div class="form-field">
          <label for="dq-to">Fecha hasta *</label>
          <input id="dq-to" type="date" formControlName="dateTo" />
        </div>
      </div>

      @if (message(); as msg) {
        <p class="form-error">{{ msg }}</p>
      }

      <div class="form-actions">
        <button type="submit" class="btn btn-primary" [disabled]="loading()">
          <svg lucideSearch aria-hidden="true"></svg>
          {{ loading() ? 'Consultando...' : 'Consultar errores' }}
        </button>
      </div>
    </form>

    @if (loading()) {
      <div class="card"><p class="empty-state">Consultando legado, STG, ERP y errores del ERP, y clasificando con el modelo...</p></div>
    } @else if (queue(); as q) {
      <!-- Indicadores -->
      <div class="dq-kpis">
        <div class="dq-kpi"><span class="dq-kpi__value">{{ summary().totalErrors }}</span><span class="dq-kpi__label">Facturas con error</span></div>
        <div class="dq-kpi dq-kpi--warn"><span class="dq-kpi__value">{{ summary().pending }}</span><span class="dq-kpi__label">Pendientes de derivar</span></div>
        <div class="dq-kpi dq-kpi--ok"><span class="dq-kpi__value">{{ summary().confirmed }}</span><span class="dq-kpi__label">Área confirmada</span></div>
        <div class="dq-kpi dq-kpi--info"><span class="dq-kpi__value">{{ summary().reassigned }}</span><span class="dq-kpi__label">Área reasignada</span></div>
        <div class="dq-kpi">
          <span class="dq-kpi__value">{{ summary().acceptanceRate != null ? (summary().acceptanceRate! | percent: '1.0-1') : '—' }}</span>
          <span class="dq-kpi__label">Aceptación de la sugerencia</span>
        </div>
      </div>

      <div class="card">
        @if (q.items.length === 0) {
          <p class="empty-state">No hay facturas con error de integración en el rango consultado.</p>
        } @else {
          <!-- Barra de herramientas -->
          <div class="dq-toolbar">
            <div class="dq-tabs" role="tablist">
              <button type="button" class="dq-tab" [class.dq-tab--active]="statusFilter() === 'pending'" (click)="setStatusFilter('pending')">Pendientes ({{ summary().pending }})</button>
              <button type="button" class="dq-tab" [class.dq-tab--active]="statusFilter() === 'decided'" (click)="setStatusFilter('decided')">Derivadas ({{ summary().confirmed + summary().reassigned }})</button>
              <button type="button" class="dq-tab" [class.dq-tab--active]="statusFilter() === 'all'" (click)="setStatusFilter('all')">Todas ({{ summary().totalErrors }})</button>
            </div>
            <select class="dq-area-filter" [ngModel]="areaFilter()" (ngModelChange)="areaFilter.set($event); clearSelection()" aria-label="Filtrar por área">
              <option value="">Todas las áreas</option>
              @for (a of summary().byArea; track a.areaName) {
                <option [value]="a.areaName">{{ a.areaName }} ({{ a.count }})</option>
              }
            </select>
            @if (canDerive) {
              <div class="dq-bulk">
                <button type="button" class="btn" [disabled]="highConfidenceSelectable().length === 0" (click)="selectHighConfidence()">
                  Seleccionar confianza alta ({{ highConfidenceSelectable().length }})
                </button>
                <button type="button" class="btn btn-primary" [disabled]="selected().size === 0 || bulkSaving()" (click)="confirmSelected()">
                  <svg lucideCircleCheck aria-hidden="true"></svg>
                  {{ bulkSaving() ? 'Guardando...' : 'Confirmar área sugerida (' + selected().size + ')' }}
                </button>
              </div>
            }
          </div>

          @if (visibleItems().length === 0) {
            <p class="empty-state">No hay facturas en esta vista.</p>
          } @else {
            <div class="table-wrap">
              <table class="table dq-table">
                <thead>
                  <tr>
                    @if (canDerive) {
                      <th class="dq-col-check">
                        <input type="checkbox" aria-label="Seleccionar todas las pendientes con sugerencia"
                               [checked]="allSelectableChecked()" [disabled]="selectableVisible().length === 0"
                               (change)="toggleAll($any($event.target).checked)" />
                      </th>
                    }
                    <th>Documento</th>
                    <th>Error de integración</th>
                    <th>Clasificación ML</th>
                    <th>Área responsable</th>
                    <th>Estado</th>
                  </tr>
                </thead>
                <tbody>
                  @for (item of visibleItems(); track rowKey(item)) {
                    @let key = rowKey(item);
                    <tr [class.dq-row--review]="item.needsManualReview && !item.derivation">
                      @if (canDerive) {
                        <td class="dq-col-check">
                          @if (isSelectable(item)) {
                            <input type="checkbox" [attr.aria-label]="'Seleccionar ' + item.documentNumber"
                                   [checked]="selected().has(key)" (change)="toggleRow(key, $any($event.target).checked)" />
                          }
                        </td>
                      }
                      <td class="dq-doc">
                        <a [routerLink]="['/transacciones/facturas/detalle', item.legacySystemCode, item.businessUnitCode, item.documentNumber]"
                           [queryParams]="{ transactionType: item.transactionType, transactionDate: item.transactionDate, from: 'derivacion' }"
                           title="Ver detalle completo de la factura">
                          {{ item.documentNumber }}
                        </a>
                        <small class="muted">{{ item.transactionDate }} · {{ item.transactionType }}</small>
                      </td>
                      <td class="dq-error" [title]="item.errorMessage">{{ preview(item.errorMessage) }}</td>
                      <td class="dq-ml">
                        @if (item.predictionAvailable) {
                          <code>{{ item.predictedCategory }}</code>
                          <div class="dq-conf">
                            <div class="dq-conf__bar"><div class="dq-conf__fill" [class.dq-conf__fill--low]="item.needsManualReview" [style.width.%]="item.confidence * 100"></div></div>
                            <span>{{ item.confidence * 100 | number: '1.0-0' }}%</span>
                          </div>
                          @if (item.needsManualReview) {
                            <span class="dq-review"><svg lucideAlertTriangle aria-hidden="true"></svg> Requiere revisión</span>
                          }
                        } @else {
                          <span class="muted">Modelo no disponible</span>
                        }
                      </td>
                      <td class="dq-area">
                        @if (canDerive) {
                          <select [ngModel]="rowArea(item)" (ngModelChange)="setRowArea(key, $event)" [attr.aria-label]="'Área para ' + item.documentNumber">
                            @if (!item.suggestedAreaName && !item.derivation) {
                              <option value="" disabled>Seleccione área</option>
                            }
                            @for (opt of areaOptions(); track opt.areaName) {
                              <option [value]="opt.areaName">{{ opt.areaName }}{{ opt.areaName === item.suggestedAreaName ? ' (sugerida)' : '' }}</option>
                            }
                          </select>
                          @if (isReassigning(item)) {
                            <input type="text" class="dq-comment" maxlength="500" placeholder="Motivo del cambio (opcional)"
                                   [ngModel]="rowComment(key)" (ngModelChange)="setRowComment(key, $event)" />
                          }
                        } @else {
                          {{ item.derivation?.finalAreaName ?? item.suggestedAreaName ?? '—' }}
                        }
                      </td>
                      <td class="dq-status">
                        @if (item.derivation; as d) {
                          <span class="dq-pill" [class.dq-pill--ok]="d.wasAccepted" [class.dq-pill--info]="!d.wasAccepted"
                                [title]="d.decidedByEmail + ' · ' + (d.decidedAtUtc | date: 'dd/MM/yyyy HH:mm') + (d.comment ? ' · Motivo: ' + d.comment : '')">
                            @if (d.wasAccepted) { <svg lucideCircleCheck aria-hidden="true"></svg> Confirmada }
                            @else { <svg lucideArrowLeftRight aria-hidden="true"></svg> Reasignada }
                          </span>
                        } @else {
                          <span class="dq-pill dq-pill--pending">Pendiente</span>
                        }
                        @if (canDerive && isDirty(item)) {
                          <button type="button" class="btn btn-sm btn-primary dq-save" [disabled]="rowSaving().has(key) || !rowArea(item)" (click)="saveRow(item)">
                            {{ rowSaving().has(key) ? '...' : (isReassigning(item) ? 'Reasignar' : 'Confirmar') }}
                          </button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <p class="dq-foot muted">
              Modelo {{ modelVersion() ?? 'no disponible' }} · Las filas marcadas "Requiere revisión" tienen confianza baja y no se seleccionan automáticamente.
            </p>
          }
        }
      </div>
    } @else {
      <div class="card"><p class="empty-state">Seleccione sistema, unidad de negocio y rango de fechas, y presione "Consultar errores".</p></div>
    }
  `,
  styles: [`
    .muted { color: var(--color-text-subtle); }
    .form-error {
      color: var(--color-error); background: var(--color-error-bg); border-radius: var(--radius-sm);
      padding: 0.5rem 0.7rem; font-size: 0.8125rem; margin: 0 0 0.85rem;
    }
    .form-actions { display: flex; gap: 0.6rem; }

    .dq-kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: 0.85rem; margin-bottom: 1.1rem; }
    .dq-kpi {
      background: var(--color-surface); border: 1px solid var(--color-border); border-radius: var(--radius-md, 8px);
      padding: 0.85rem 1rem; display: flex; flex-direction: column; gap: 0.2rem; border-left: 4px solid var(--color-border-strong);
    }
    .dq-kpi--warn { border-left-color: #f59e0b; }
    .dq-kpi--ok { border-left-color: var(--color-success); }
    .dq-kpi--info { border-left-color: var(--color-brand); }
    .dq-kpi__value { font-size: 1.5rem; font-weight: 700; color: var(--color-ink); line-height: 1.1; }
    .dq-kpi__label { font-size: 0.78rem; color: var(--color-text-muted); }

    .dq-toolbar { display: flex; align-items: center; gap: 0.75rem; flex-wrap: wrap; margin-bottom: 0.9rem; }
    .dq-tabs { display: inline-flex; border: 1px solid var(--color-border-strong); border-radius: var(--radius-sm, 6px); overflow: hidden; }
    .dq-tab { background: var(--color-surface); border: 0; padding: 0.4rem 0.8rem; font-size: 0.8125rem; cursor: pointer; color: var(--color-text-muted); }
    .dq-tab + .dq-tab { border-left: 1px solid var(--color-border-strong); }
    .dq-tab--active { background: var(--color-brand-light); color: var(--color-brand); font-weight: 600; }
    .dq-area-filter { padding: 0.4rem 0.6rem; font-size: 0.8125rem; border: 1px solid var(--color-border-strong); border-radius: var(--radius-sm, 6px); max-width: 280px; }
    .dq-bulk { display: flex; gap: 0.5rem; margin-left: auto; flex-wrap: wrap; }
    .dq-bulk .btn svg { width: 15px; height: 15px; }

    .dq-table td { vertical-align: top; }
    .dq-col-check { width: 2rem; text-align: center; }
    .dq-doc { display: flex; flex-direction: column; gap: 0.1rem; min-width: 150px; }
    .dq-ellipsis { max-width: 190px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .dq-error { max-width: 320px; font-size: 0.8125rem; color: var(--color-text); }
    .dq-ml { min-width: 170px; }
    .dq-ml code { font-size: 0.75rem; font-weight: 600; background: var(--color-bg-soft); padding: 0.1rem 0.35rem; border-radius: 3px; }
    .dq-conf { display: flex; align-items: center; gap: 0.4rem; margin-top: 0.3rem; font-size: 0.75rem; color: var(--color-text-muted); }
    .dq-conf__bar { width: 70px; height: 6px; background: var(--color-bg-soft); border-radius: 3px; overflow: hidden; }
    .dq-conf__fill { height: 100%; background: var(--color-success); }
    .dq-conf__fill--low { background: #f59e0b; }
    .dq-review { display: inline-flex; align-items: center; gap: 0.25rem; margin-top: 0.3rem; font-size: 0.72rem; font-weight: 600; color: var(--color-warning); }
    .dq-review svg { width: 13px; height: 13px; }
    .dq-row--review { background: var(--color-warning-bg); }
    .dq-area { min-width: 230px; }
    .dq-area select, .dq-comment {
      width: 100%; padding: 0.35rem 0.5rem; font-size: 0.8125rem;
      border: 1px solid var(--color-border-strong); border-radius: 4px; background: var(--color-surface);
    }
    .dq-comment { margin-top: 0.35rem; }
    .dq-status { min-width: 120px; }
    .dq-pill {
      display: inline-flex; align-items: center; gap: 0.25rem; font-size: 0.75rem; font-weight: 600;
      padding: 0.15rem 0.5rem; border-radius: 999px; white-space: nowrap;
    }
    .dq-pill svg { width: 13px; height: 13px; }
    .dq-pill--pending { background: var(--color-warning-bg); color: var(--color-warning); }
    .dq-pill--ok { background: var(--color-success-bg); color: var(--color-success); }
    .dq-pill--info { background: var(--color-brand-light); color: var(--color-brand); }
    .dq-save { display: block; margin-top: 0.4rem; }
    .btn-sm { padding: 0.3rem 0.65rem; font-size: 0.78rem; }
    .dq-foot { font-size: 0.75rem; margin: 0.75rem 0 0; }
  `]
})
export class DerivationQueueComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly invoiceService = inject(InvoiceService);
  private readonly legacySystemService = inject(LegacySystemService);
  private readonly queueService = inject(DerivationQueueService);

  /** Solo Administrador y Usuario derivan; el Auditor consulta. */
  protected readonly canDerive = this.auth.hasRole('Administrador', 'Usuario');

  protected readonly legacySystems = signal<LegacySystem[]>([]);
  protected readonly businessUnits = signal<BusinessUnit[]>([]);
  protected readonly areaOptions = signal<AreaOption[]>([]);
  protected readonly loading = signal(false);
  protected readonly message = signal<string | null>(null);

  protected readonly queue = this.queueService.lastResult;
  protected readonly statusFilter = signal<StatusFilter>('pending');
  protected readonly areaFilter = signal('');
  protected readonly selected = signal<Set<string>>(new Set());
  protected readonly rowAreas = signal<Record<string, string>>({});
  protected readonly rowComments = signal<Record<string, string>>({});
  protected readonly rowSaving = signal<Set<string>>(new Set());
  protected readonly bulkSaving = signal(false);

  protected readonly form = this.fb.nonNullable.group({
    legacySystemCode: [''],
    businessUnitCode: [''],
    dateFrom: [''],
    dateTo: ['']
  });

  protected readonly summary = computed<DerivationQueueSummary>(() => this.buildSummary(this.queue()?.items ?? []));

  protected readonly modelVersion = computed(() => this.queue()?.items.find(i => i.modelVersion)?.modelVersion ?? null);

  protected readonly visibleItems = computed(() => {
    const status = this.statusFilter();
    const area = this.areaFilter();
    return (this.queue()?.items ?? []).filter(i => {
      if (status === 'pending' && i.derivation) return false;
      if (status === 'decided' && !i.derivation) return false;
      if (area && (i.derivation?.finalAreaName ?? i.suggestedAreaName ?? 'Sin área sugerida') !== area) return false;
      return true;
    });
  });

  protected readonly selectableVisible = computed(() => this.visibleItems().filter(i => this.isSelectable(i)));

  protected readonly highConfidenceSelectable = computed(() =>
    this.selectableVisible().filter(i => !i.needsManualReview && !this.selected().has(this.rowKey(i))));

  protected readonly allSelectableChecked = computed(() => {
    const selectable = this.selectableVisible();
    return selectable.length > 0 && selectable.every(i => this.selected().has(this.rowKey(i)));
  });

  ngOnInit(): void {
    this.legacySystemService.getAll().subscribe(data => this.legacySystems.set(data));
    this.invoiceService.getAreaOptions().subscribe({
      next: options => this.areaOptions.set(options),
      error: () => this.message.set('No se pudo cargar el catálogo de áreas.')
    });

    // Restaura la última consulta (p. ej. al volver del detalle de una factura).
    const last = this.queueService.lastFilter();
    if (last) {
      this.form.setValue(last);
      this.legacySystemService.getBusinessUnits(last.legacySystemCode).subscribe(data => this.businessUnits.set(data));
    }
  }

  protected onLegacySystemChange(): void {
    const code = this.form.controls.legacySystemCode.value;
    this.form.controls.businessUnitCode.setValue('');
    this.businessUnits.set([]);
    if (code) {
      this.legacySystemService.getBusinessUnits(code).subscribe(data => this.businessUnits.set(data));
    }
  }

  protected load(): void {
    const filter = this.form.getRawValue();
    if (!filter.legacySystemCode || !filter.businessUnitCode || !filter.dateFrom || !filter.dateTo) {
      this.message.set('Sistema origen, unidad de negocio, fecha desde y fecha hasta son obligatorios.');
      return;
    }

    this.message.set(null);
    this.loading.set(true);
    this.resetRowState();

    this.queueService.getQueue(filter).subscribe({
      next: result => {
        this.queueService.lastFilter.set(filter);
        this.queueService.lastResult.set(result);
        this.statusFilter.set(result.summary.pending > 0 ? 'pending' : 'all');
        this.areaFilter.set('');
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.loading.set(false);
        this.message.set(this.errorText(err, 'Ocurrió un error al consultar la bandeja. Intenta nuevamente.'));
      }
    });
  }

  protected setStatusFilter(filter: StatusFilter): void {
    this.statusFilter.set(filter);
    this.clearSelection();
  }

  protected rowKey(item: DerivationQueueItem): string {
    return `${item.legacySystemCode}|${item.businessUnitCode}|${item.documentNumber}`;
  }

  protected preview(text: string): string {
    return text.length > 140 ? `${text.slice(0, 140)}...` : text;
  }

  /** Seleccionable para confirmación en lote: pendiente y con área sugerida. */
  protected isSelectable(item: DerivationQueueItem): boolean {
    return !item.derivation && !!item.suggestedAreaName;
  }

  protected toggleRow(key: string, checked: boolean): void {
    const next = new Set(this.selected());
    if (checked) { next.add(key); } else { next.delete(key); }
    this.selected.set(next);
  }

  protected toggleAll(checked: boolean): void {
    this.selected.set(checked ? new Set(this.selectableVisible().map(i => this.rowKey(i))) : new Set());
  }

  protected selectHighConfidence(): void {
    const next = new Set(this.selected());
    this.highConfidenceSelectable().forEach(i => next.add(this.rowKey(i)));
    this.selected.set(next);
  }

  protected clearSelection(): void {
    this.selected.set(new Set());
  }

  /** Área mostrada en la fila: la editada por el usuario, la decisión vigente o la sugerida. */
  protected rowArea(item: DerivationQueueItem): string {
    return this.rowAreas()[this.rowKey(item)] ?? item.derivation?.finalAreaName ?? item.suggestedAreaName ?? '';
  }

  protected setRowArea(key: string, areaName: string): void {
    this.rowAreas.update(current => ({ ...current, [key]: areaName }));
  }

  protected rowComment(key: string): string {
    return this.rowComments()[key] ?? '';
  }

  protected setRowComment(key: string, comment: string): void {
    this.rowComments.update(current => ({ ...current, [key]: comment }));
  }

  /** El área elegida difiere de la sugerida por el modelo. */
  protected isReassigning(item: DerivationQueueItem): boolean {
    const area = this.rowArea(item);
    return !!area && area !== item.suggestedAreaName;
  }

  /** La fila tiene algo por guardar: pendiente, o una decisión cuya área se cambió. */
  protected isDirty(item: DerivationQueueItem): boolean {
    if (!item.derivation) return true;
    const edited = this.rowAreas()[this.rowKey(item)];
    return edited !== undefined && edited !== item.derivation.finalAreaName;
  }

  protected saveRow(item: DerivationQueueItem): void {
    const key = this.rowKey(item);
    const finalArea = this.rowArea(item);
    if (!finalArea) return;

    this.rowSaving.update(s => new Set(s).add(key));
    const comment = this.isReassigning(item) ? this.rowComment(key).trim() || undefined : undefined;

    this.submit([this.toDecision(item, finalArea, comment)], () => {
      this.rowSaving.update(s => { const n = new Set(s); n.delete(key); return n; });
    });
  }

  protected confirmSelected(): void {
    const keys = this.selected();
    const items = (this.queue()?.items ?? []).filter(i => keys.has(this.rowKey(i)) && i.suggestedAreaName);
    if (items.length === 0) return;

    this.bulkSaving.set(true);
    this.submit(items.map(i => this.toDecision(i, i.suggestedAreaName!, undefined)), () => this.bulkSaving.set(false));
  }

  private toDecision(item: DerivationQueueItem, finalAreaName: string, comment: string | undefined): BulkAreaDerivationItem {
    return {
      legacySystemCode: item.legacySystemCode,
      businessUnitCode: item.businessUnitCode,
      documentNumber: item.documentNumber,
      predictedCategory: item.predictedCategory,
      confidence: item.predictionAvailable ? item.confidence : undefined,
      modelVersion: item.modelVersion,
      suggestedAreaName: item.suggestedAreaName ?? NO_SUGGESTION,
      finalAreaName,
      comment
    };
  }

  private submit(decisions: BulkAreaDerivationItem[], done: () => void): void {
    this.message.set(null);
    this.queueService.saveDecisions(decisions).subscribe({
      next: results => {
        const byKey = new Map(results.map(r => [`${r.legacySystemCode}|${r.businessUnitCode}|${r.documentNumber}`, r.derivation]));
        const current = this.queue();
        if (current) {
          const items = current.items.map(i => byKey.has(this.rowKey(i)) ? { ...i, derivation: byKey.get(this.rowKey(i)) } : i);
          this.queueService.lastResult.set({ items, summary: this.buildSummary(items) } as DerivationQueue);
        }

        // Limpia selección y ediciones de las filas guardadas.
        const saved = new Set(byKey.keys());
        this.selected.update(s => new Set([...s].filter(k => !saved.has(k))));
        this.rowAreas.update(r => Object.fromEntries(Object.entries(r).filter(([k]) => !saved.has(k))));
        this.rowComments.update(r => Object.fromEntries(Object.entries(r).filter(([k]) => !saved.has(k))));
        done();
      },
      error: (err: HttpErrorResponse) => {
        this.message.set(this.errorText(err, 'No se pudo registrar la derivación. Intenta nuevamente.'));
        done();
      }
    });
  }

  /** Misma regla que el backend (DerivationQueueController.BuildSummary), recalculada tras guardar. */
  private buildSummary(items: DerivationQueueItem[]): DerivationQueueSummary {
    const confirmed = items.filter(i => i.derivation?.wasAccepted).length;
    const reassigned = items.filter(i => i.derivation && !i.derivation.wasAccepted).length;
    const decided = confirmed + reassigned;
    const counts = new Map<string, number>();
    items.forEach(i => {
      const area = i.derivation?.finalAreaName ?? i.suggestedAreaName ?? 'Sin área sugerida';
      counts.set(area, (counts.get(area) ?? 0) + 1);
    });

    return {
      totalErrors: items.length,
      pending: items.length - decided,
      confirmed,
      reassigned,
      acceptanceRate: decided === 0 ? null : confirmed / decided,
      byArea: [...counts.entries()].map(([areaName, count]) => ({ areaName, count })).sort((a, b) => b.count - a.count)
    };
  }

  private resetRowState(): void {
    this.selected.set(new Set());
    this.rowAreas.set({});
    this.rowComments.set({});
  }

  private errorText(err: HttpErrorResponse, fallback: string): string {
    if (typeof err.error === 'string' && err.error) return err.error;
    const body = err.error as { detail?: string; title?: string } | null;
    return body?.detail ?? body?.title ?? fallback;
  }
}
