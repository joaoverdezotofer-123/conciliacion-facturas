import { Component, Input } from '@angular/core';
import { LucideCircleCheck, LucideCircleX, LucideClock, LucideCircleDashed } from '@lucide/angular';
import { StatusLabelPipe } from '../pipes/status-label.pipe';

/**
 * Muestra el estado de una etapa de trazabilidad con ícono + texto (nunca solo color),
 * para cumplir con accesibilidad y claridad visual.
 */
@Component({
  selector: 'app-status-badge',
  standalone: true,
  imports: [StatusLabelPipe, LucideCircleCheck, LucideCircleX, LucideClock, LucideCircleDashed],
  template: `
    <span class="status-badge" [class]="'status-badge--' + variant">
      @switch (variant) {
        @case ('ok') { <svg lucideCircleCheck aria-hidden="true"></svg> }
        @case ('error') { <svg lucideCircleX aria-hidden="true"></svg> }
        @case ('pending') { <svg lucideClock aria-hidden="true"></svg> }
        @default { <svg lucideCircleDashed aria-hidden="true"></svg> }
      }
      <span class="status-badge__text">{{ status | statusLabel }}</span>
    </span>
  `,
  styles: [`
    .status-badge {
      display: inline-flex;
      align-items: center;
      gap: 0.35rem;
      padding: 0.25rem 0.65rem;
      border-radius: var(--radius-pill);
      font-size: 0.8rem;
      font-weight: 700;
      line-height: 1.4;
    }
    .status-badge svg { width: 14px; height: 14px; flex-shrink: 0; }
    .status-badge--ok { background: var(--color-success-bg); color: var(--color-success); }
    .status-badge--error { background: var(--color-error-bg); color: var(--color-error); }
    .status-badge--pending { background: var(--color-warning-bg); color: var(--color-warning); }
    .status-badge--notfound { background: var(--color-info-bg); color: var(--color-info); }
  `]
})
export class StatusBadgeComponent {
  @Input({ required: true }) status!: string;

  get variant(): string {
    switch (this.status) {
      case 'Ok':
      case 'Reconciled':
        return 'ok';
      case 'Error':
      case 'Inconsistent':
        return 'error';
      case 'Pending':
      case 'NotAvailable':
        return 'pending';
      default:
        return 'notfound';
    }
  }
}
