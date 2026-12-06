import { Pipe, PipeTransform } from '@angular/core';

const LABELS: Record<string, string> = {
  // Estados finales de factura (InvoiceFinalStatus)
  Reconciled: 'Conciliada',
  Inconsistent: 'Inconsistente',
  Error: 'Error',
  NotAvailable: 'N/D',
  NotExtracted: 'No extraída',
  // Estados de etapa (StageStatus)
  Ok: 'Correcto',
  Pending: 'Pendiente',
  NotFound: 'No encontrado'
};

/** Traduce los valores de estado (enums del backend) a etiquetas legibles en español. */
@Pipe({ name: 'statusLabel' })
export class StatusLabelPipe implements PipeTransform {
  transform(value: string | undefined | null): string {
    if (!value) {
      return '-';
    }
    return LABELS[value] ?? value;
  }
}
