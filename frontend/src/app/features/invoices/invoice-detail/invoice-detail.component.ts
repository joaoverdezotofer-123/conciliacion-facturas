import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { LucideArrowLeft, LucideSearch } from '@lucide/angular';
import { InvoiceService } from '../../../core/services/invoice.service';
import {
  DiagnosticResult,
  IntelligentErrorPrediction,
  InvoiceTrace,
  ReconciliationResult
} from '../../../core/models';
import { TraceabilityComponent } from '../traceability/traceability.component';
import { ReconciliationComponent } from '../reconciliation/reconciliation.component';
import { DiagnosticResultComponent } from '../../../shared/components/diagnostic-result.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge.component';

type TabId = 'resumen' | 'trazabilidad' | 'conciliacion' | 'error';

/** Detalle de factura: información legado, trazabilidad, STG, ERP, conciliación y error+diagnóstico. */
@Component({
  selector: 'app-invoice-detail',
  standalone: true,
  imports: [
    RouterLink,
    TraceabilityComponent,
    ReconciliationComponent,
    DiagnosticResultComponent,
    StatusBadgeComponent,
    LucideArrowLeft,
    LucideSearch
  ],
  template: `
    @if (fromDerivationQueue) {
      <a routerLink="/derivacion" class="btn back-link">
        <svg lucideArrowLeft aria-hidden="true"></svg>
        Volver a la bandeja de derivación
      </a>
    } @else {
      <a routerLink=".." class="btn back-link">
        <svg lucideArrowLeft aria-hidden="true"></svg>
        Volver a la búsqueda
      </a>
    }

    @if (trace(); as t) {
      <div class="card header-card">
        <div class="header-card__row">
          <div><span class="label">Sistema origen</span><strong>{{ t.legacySystemCode }}</strong></div>
          <div><span class="label">Unidad de negocio</span><strong>{{ t.businessUnitCode }}</strong></div>
          <div><span class="label">Documento</span><strong>{{ t.documentNumber }}</strong></div>
          <div>
            <span class="label">Estado general</span>
            @if (t.finalStatus) {
              <app-status-badge [status]="t.finalStatus" />
            } @else {
              <span>Ver Conciliación</span>
            }
          </div>
        </div>
      </div>

      <div class="tabs">
        <button type="button" class="tab-button" [class.tab-button--active]="activeTab() === 'resumen'" (click)="activeTab.set('resumen')">Resumen</button>
        <button type="button" class="tab-button" [class.tab-button--active]="activeTab() === 'trazabilidad'" (click)="activeTab.set('trazabilidad')">Trazabilidad</button>
        <button type="button" class="tab-button" [class.tab-button--active]="activeTab() === 'conciliacion'" (click)="loadReconciliation()">Conciliación</button>
        <button type="button" class="tab-button" [class.tab-button--active]="activeTab() === 'error'" (click)="activeTab.set('error')">Error</button>
      </div>

      <div class="card">
        @switch (activeTab()) {
          @case ('resumen') {
            <p>Documento <strong>{{ t.documentNumber }}</strong> de la unidad <strong>{{ t.businessUnitCode }}</strong>.</p>
            @if (t.failureStage) { <p>Punto probable de falla: <strong>{{ t.failureStage }}</strong></p> }
          }
          @case ('trazabilidad') {
            <app-traceability [trace]="t" />
          }
          @case ('conciliacion') {
            <app-reconciliation [result]="reconciliation()" />
          }
          @case ('error') {
            @if (!diagnostic()) {
              <button type="button" class="btn" (click)="loadDiagnostic()">
                <svg lucideSearch aria-hidden="true"></svg>
                Ver diagnóstico
              </button>
            } @else {
              <app-diagnostic-result
                [result]="diagnostic()"
                [intelligentPrediction]="intelligentPrediction()"
                [legacySystemCode]="legacySystemCode"
                [businessUnitCode]="businessUnitCode"
                [documentNumber]="documentNumber" />
            }
          }
        }
      </div>
    } @else {
      <p class="empty-state">Cargando factura...</p>
    }
  `,
  styles: [`
    .back-link { margin-bottom: 1.1rem; }
    .header-card__row { display: flex; gap: 2rem; flex-wrap: wrap; align-items: center; }
    .label { display: block; font-size: 0.75rem; color: var(--color-text-muted); margin-bottom: 0.15rem; }
  `]
})
export class InvoiceDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly invoiceService = inject(InvoiceService);

  protected readonly activeTab = signal<TabId>('resumen');
  protected readonly trace = signal<InvoiceTrace | null>(null);
  protected readonly reconciliation = signal<ReconciliationResult | null>(null);
  protected readonly diagnostic = signal<DiagnosticResult | null>(null);
  protected readonly intelligentPrediction = signal<IntelligentErrorPrediction | null>(null);

  protected legacySystemCode!: string;
  protected businessUnitCode!: string;
  protected documentNumber!: string;
  private transactionType?: string;
  private transactionDate?: string;
  /** El detalle se abrió desde la bandeja de derivación: "Volver" regresa allí. */
  protected fromDerivationQueue = false;

  ngOnInit(): void {
    this.legacySystemCode = this.route.snapshot.paramMap.get('legacySystemCode')!;
    this.businessUnitCode = this.route.snapshot.paramMap.get('businessUnitCode')!;
    this.documentNumber = this.route.snapshot.paramMap.get('documentNumber')!;
    // Hints opcionales (fast path): vienen de la fila de búsqueda ya cargada, de modo que el
    // backend acote la consulta al legado real a pocos días en vez de escanear todo el histórico.
    this.transactionType = this.route.snapshot.queryParamMap.get('transactionType') ?? undefined;
    this.transactionDate = this.route.snapshot.queryParamMap.get('transactionDate') ?? undefined;
    this.fromDerivationQueue = this.route.snapshot.queryParamMap.get('from') === 'derivacion';

    this.invoiceService.getTrace(this.legacySystemCode, this.businessUnitCode, this.documentNumber, this.transactionType, this.transactionDate)
      .subscribe(trace => this.trace.set(trace));
  }

  protected loadReconciliation(): void {
    this.activeTab.set('conciliacion');
    if (this.reconciliation()) { return; }

    this.invoiceService.getReconciliation(this.legacySystemCode, this.businessUnitCode, this.documentNumber, this.transactionType, this.transactionDate)
      .subscribe(result => this.reconciliation.set(result));
  }

  protected loadDiagnostic(): void {
    this.invoiceService.getDiagnostic(this.legacySystemCode, this.businessUnitCode, this.documentNumber, this.transactionType, this.transactionDate)
      .subscribe(result => this.diagnostic.set(result));

    this.invoiceService.getIntelligentDiagnostic(this.legacySystemCode, this.businessUnitCode, this.documentNumber, this.transactionType, this.transactionDate)
      .subscribe({
        next: pred => this.intelligentPrediction.set(pred),
        error: () => this.intelligentPrediction.set({
          isAvailable: false,
          confidence: 0,
          needsManualReview: false,
          topPredictions: [],
          reason: 'No disponible'
        })
      });
  }
}
