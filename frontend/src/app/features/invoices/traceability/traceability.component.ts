import { Component, Input } from '@angular/core';
import { LucideChevronRight } from '@lucide/angular';
import { StatusBadgeComponent } from '../../../shared/components/status-badge.component';
import { InvoiceTrace } from '../../../core/models';

/**
 * Trazabilidad Legado -> STG -> Error BI -> ERP en la nube, con ícono + texto
 * (nunca solo color) para cada etapa.
 */
@Component({
  selector: 'app-traceability',
  standalone: true,
  imports: [StatusBadgeComponent, LucideChevronRight],
  template: `
    @if (trace) {
      <div class="pipeline">
        <div class="pipeline__stage">
          <div class="pipeline__stage-title">Legado</div>
          <app-status-badge [status]="trace.legacy.status" />
          @if (trace.legacy.message) { <p class="pipeline__message">{{ trace.legacy.message }}</p> }
        </div>
        <div class="pipeline__arrow"><svg lucideChevronRight aria-hidden="true"></svg></div>
        <div class="pipeline__stage">
          <div class="pipeline__stage-title">STG</div>
          <app-status-badge [status]="trace.stg.status" />
          @if (trace.stg.message) { <p class="pipeline__message">{{ trace.stg.message }}</p> }
        </div>
        <div class="pipeline__arrow"><svg lucideChevronRight aria-hidden="true"></svg></div>
        <div class="pipeline__stage">
          <div class="pipeline__stage-title">Error BI</div>
          <app-status-badge [status]="trace.error.status" />
          @if (trace.error.message) { <p class="pipeline__message">{{ trace.error.message }}</p> }
        </div>
        <div class="pipeline__arrow"><svg lucideChevronRight aria-hidden="true"></svg></div>
        <div class="pipeline__stage">
          <div class="pipeline__stage-title">ERP en la nube</div>
          <app-status-badge [status]="trace.erp.status" />
          @if (trace.erp.message) { <p class="pipeline__message">{{ trace.erp.message }}</p> }
        </div>
      </div>

      <div class="trace-summary">
        <span>Estado general:</span>
        @if (trace.finalStatus) {
          <app-status-badge [status]="trace.finalStatus" />
        } @else {
          <span>Existe en ERP; ver pestaña Conciliación para el estado definitivo.</span>
        }
        @if (trace.failureStage) {
          <span class="trace-summary__failure">Punto probable de falla: {{ trace.failureStage }}</span>
        }
      </div>
    }
  `,
  styles: [`
    .pipeline__arrow svg { width: 20px; height: 20px; }
    .pipeline__message { font-size: 0.75rem; color: var(--color-text-muted); margin: 0.5rem 0 0; }
    .trace-summary { margin-top: 1.1rem; display: flex; align-items: center; gap: 0.75rem; flex-wrap: wrap; font-size: 0.875rem; }
    .trace-summary__failure {
      color: var(--color-error); font-weight: 700; background: var(--color-error-bg);
      padding: 0.3rem 0.65rem; border-radius: var(--radius-sm);
    }
  `]
})
export class TraceabilityComponent {
  @Input() trace: InvoiceTrace | null = null;
}
