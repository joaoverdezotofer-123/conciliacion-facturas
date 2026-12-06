import { Component, Input } from '@angular/core';
import { ReconciliationResult } from '../../../core/models';

/**
 * Motor visual de conciliación: LEGADO vs ERP (nunca STG vs ERP).
 * Compara campo por campo: Documento, Unidad (vía ErpOrganizationName), Fecha, Total, Tipo.
 */
@Component({
  selector: 'app-reconciliation',
  standalone: true,
  template: `
    @if (result) {
      <p class="reconciliation-status" [class.reconciliation-status--ok]="result.isReconciled">
        {{ result.isReconciled ? 'Conciliada: todos los campos coinciden entre Legado y ERP en la nube.' : 'Se encontraron diferencias entre el Legado y ERP en la nube.' }}
      </p>

      @if (result.differences.length > 0) {
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr><th>Campo</th><th>Valor legado</th><th>Valor ERP</th><th>Coincide</th></tr>
            </thead>
            <tbody>
              @for (diff of result.differences; track diff.field) {
                <tr [class.row--mismatch]="!diff.match">
                  <td>{{ diff.field }}</td>
                  <td>{{ diff.legacyValue ?? '-' }}</td>
                  <td>{{ diff.erpValue ?? '-' }}</td>
                  <td>
                    {{ diff.match ? 'Sí' : 'No' }}
                    @if (diff.note) {
                      <small class="field-note">{{ diff.note }}</small>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <p class="empty-state">La factura no existe en ERP en la nube; no es posible comparar campos.</p>
      }
    }
  `,
  styles: [`
    .field-note { display: block; font-weight: 400; color: var(--color-text-muted); font-size: 0.75rem; margin-top: 0.15rem; }
    .reconciliation-status {
      font-size: 0.875rem; font-weight: 700; color: var(--color-error);
      background: var(--color-error-bg); border-radius: var(--radius-sm);
      padding: 0.6rem 0.85rem; margin-bottom: 1rem; display: inline-block;
    }
    .reconciliation-status--ok { color: var(--color-success); background: var(--color-success-bg); }
    .row--mismatch td { background: var(--color-error-bg); }
  `]
})
export class ReconciliationComponent {
  @Input() result: ReconciliationResult | null = null;
}
