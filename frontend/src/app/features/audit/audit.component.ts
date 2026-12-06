import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { LucideShieldCheck } from '@lucide/angular';
import { AuditService } from '../../core/services/audit.service';
import { AuditLog } from '../../core/models';

@Component({
  selector: 'app-audit',
  standalone: true,
  imports: [DatePipe, LucideShieldCheck],
  template: `
    <h1 class="page-title"><svg lucideShieldCheck class="title-icon" aria-hidden="true"></svg> Auditoría</h1>
    <p class="page-subtitle">Registro de acciones realizadas por los usuarios sobre el sistema.</p>

    <div class="card">
      @if (logs().length === 0) {
        <p class="empty-state">No hay registros de auditoría todavía.</p>
      } @else {
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr><th>Fecha</th><th>Usuario</th><th>Acción</th><th>Sistema</th><th>Unidad</th><th>Documento</th><th>Resultado</th><th>Detalle</th></tr>
            </thead>
            <tbody>
              @for (log of logs(); track log.id) {
                <tr>
                  <td>{{ log.createdAt | date: 'short' }}</td>
                  <td>{{ log.userEmail }}</td>
                  <td>{{ log.action }}</td>
                  <td>{{ log.legacySystemCode ?? '-' }}</td>
                  <td>{{ log.businessUnitCode ?? '-' }}</td>
                  <td>{{ log.documentNumber ?? '-' }}</td>
                  <td><span class="result-chip" [class]="'result-chip--' + resultVariant(log.result)">{{ log.result }}</span></td>
                  <td>{{ log.details ?? '-' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    </div>
  `,
  styles: [`
    .title-icon { width: 20px; height: 20px; color: var(--color-brand); vertical-align: -3px; margin-right: 0.35rem; }
    .result-chip {
      display: inline-block; padding: 0.2rem 0.6rem; border-radius: var(--radius-pill);
      font-size: 0.75rem; font-weight: 700;
    }
    .result-chip--ok { background: var(--color-success-bg); color: var(--color-success); }
    .result-chip--error { background: var(--color-error-bg); color: var(--color-error); }
    .result-chip--neutral { background: var(--color-info-bg); color: var(--color-info); }
  `]
})
export class AuditComponent implements OnInit {
  private readonly auditService = inject(AuditService);
  protected readonly logs = signal<AuditLog[]>([]);

  ngOnInit(): void {
    this.auditService.getAll().subscribe(data => this.logs.set(data));
  }

  protected resultVariant(result: string): 'ok' | 'error' | 'neutral' {
    const normalized = (result ?? '').toLowerCase();
    if (normalized.includes('error') || normalized.includes('fail') || normalized.includes('denegad')) {
      return 'error';
    }
    if (normalized.includes('exito') || normalized.includes('éxito') || normalized.includes('success') || normalized.includes('ok')) {
      return 'ok';
    }
    return 'neutral';
  }
}
