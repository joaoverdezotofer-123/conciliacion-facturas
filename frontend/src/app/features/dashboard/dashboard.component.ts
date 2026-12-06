import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe, SlicePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import {
  LucideFileStack,
  LucideCircleCheck,
  LucideCircleAlert,
  LucideCircleX,
  LucideChartBar,
  LucideClock,
  LucideAlertTriangle
} from '@lucide/angular';
import { DashboardService } from '../../core/services/dashboard.service';
import { DashboardSummary } from '../../core/models';
import { BarChartComponent } from '../../shared/components/bar-chart.component';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    RouterLink,
    DecimalPipe,
    DatePipe,
    SlicePipe,
    BarChartComponent,
    LucideFileStack,
    LucideCircleCheck,
    LucideCircleAlert,
    LucideCircleX,
    LucideChartBar,
    LucideClock,
    LucideAlertTriangle
  ],
  template: `
    <h1 class="page-title">Dashboard Crítico</h1>
    <p class="page-subtitle">Indicadores de conciliación, errores y operaciones (se actualizan automáticamente en segundo plano)</p>

    @if (summary(); as data) {
      <!-- RANGO DE FECHAS MOSTRADO -->
      <p class="range-note">
        <strong>Período mostrado:</strong>
        del {{ data.dateFrom | date: 'dd/MM/yyyy' }} al {{ data.dateTo | date: 'dd/MM/yyyy' }}
        (últimos 7 días hasta hoy, según la fecha del documento).
        <strong>Procesados</strong> son los documentos generados en los sistemas legados;
        <strong>enviados al ERP</strong> son, de esos, los que ya existen en ERP en la nube.
      </p>

      <!-- SECCIÓN 1: KPIs CRÍTICOS -->
      <div class="kpi-grid">
        <!-- Tasa de Conciliación -->
        <div class="kpi-card kpi-card--success">
          <span class="kpi-icon"><svg lucideCircleCheck aria-hidden="true"></svg></span>
          <div class="kpi-content">
            <span class="kpi-value">{{ data.conciliationRate | number: '1.1-1' }}%</span>
            <small>Tasa de Conciliación</small>
          </div>
        </div>

        <!-- Documentos en Errores -->
        <div class="kpi-card kpi-card--error">
          <span class="kpi-icon"><svg lucideCircleX aria-hidden="true"></svg></span>
          <div class="kpi-content">
            <span class="kpi-value">{{ data.counters.error }}</span>
            <small>Documentos en Error</small>
            <p class="kpi-detail">{{ percent(data.counters.error, data.counters.totalLegacy) | number: '1.1-1' }}% de los procesados</p>
          </div>
        </div>

        <!-- Documentos procesados = generados en los legados dentro del rango -->
        <div class="kpi-card kpi-card--info">
          <span class="kpi-icon"><svg lucideFileStack aria-hidden="true"></svg></span>
          <div class="kpi-content">
            <span class="kpi-value">{{ data.generatedInLegacy | number }}</span>
            <small>Procesados</small>
            <p class="kpi-detail">Documentos generados en los sistemas legados en el período</p>
          </div>
        </div>

        <!-- Documentos enviados al ERP -->
        <div class="kpi-card kpi-card--info">
          <span class="kpi-icon"><svg lucideChartBar aria-hidden="true"></svg></span>
          <div class="kpi-content">
            <span class="kpi-value">{{ data.sentToErp | number }}</span>
            <small>Enviados al ERP</small>
            <p class="kpi-detail">
              {{ percent(data.sentToErp, data.generatedInLegacy) | number: '1.1-1' }}% de los procesados.
              @if (data.existsOnlyInErp > 0) {
                Además, {{ data.existsOnlyInErp | number }} existen solo en el ERP.
              }
            </p>
          </div>
        </div>
      </div>

      <!-- SECCIÓN 2: ANÁLISIS DE ERRORES -->
      <div class="cards-grid">
        <!-- Top 5 Errores -->
        <section class="card">
          <h2 class="card__title"><svg lucideChartBar aria-hidden="true"></svg> Top 5 Errores Comunes</h2>
          @if (data.topErrorCategories.length === 0) {
            <p class="empty-state">✅ No hay errores registrados.</p>
          } @else {
            <app-bar-chart [labels]="categoryLabels()" [data]="categoryCounts()" color="#dc2626" style="--chart-height: 220px" />
          }
        </section>

        <!-- Unidad de Negocio Crítica + Última Sincronización -->
        <section class="card">
          <h2 class="card__title"><svg lucideAlertTriangle aria-hidden="true"></svg> Información Operativa</h2>
          <div class="info-block">
            <div class="info-row">
              <span class="info-label">Unidad de Negocio Crítica:</span>
              <span class="info-value">{{ data.criticalBusinessUnit || 'N/A' }}</span>
            </div>
            <div class="info-row">
              <span class="info-label">Última Sincronización:</span>
              <span class="info-value">{{ data.lastErpSync | date: 'short' }}</span>
            </div>
            <div class="info-row">
              <span class="info-label">Documentos generados en los legados:</span>
              <span class="info-value">{{ data.counters.totalLegacy | number }}</span>
            </div>
            <div class="info-row">
              <span class="info-label">Existen solo en el ERP:</span>
              <span class="info-value">{{ data.existsOnlyInErp | number }}</span>
            </div>
          </div>
        </section>
      </div>

      <!-- SECCIÓN 3: ÚLTIMAS FACTURAS CON ERROR (opcional, muy resumida) -->
      @if (data.recentErrors.length > 0) {
        <section class="card card--secondary">
          <h2 class="card__title">Últimas 5 Facturas con Error</h2>
          <div class="table-wrap">
            <table class="table table--compact">
              <thead>
                <tr><th>Documento</th><th>Unidad</th><th>Error</th></tr>
              </thead>
              <tbody>
                @for (item of data.recentErrors.slice(0, 5); track item.legacySystemCode + item.businessUnitCode + item.documentNumber) {
                  <tr>
                    <td>
                      <a [routerLink]="['/transacciones/facturas/detalle', item.legacySystemCode, item.businessUnitCode, item.documentNumber]" class="link">
                        {{ item.documentNumber }}
                      </a>
                    </td>
                    <td>{{ item.businessUnitCode }}</td>
                    <td class="error-text">{{ item.errorMessage | slice: 0:40 }}...</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
    } @else if (error()) {
      <p class="error-msg">{{ error() }}</p>
    } @else {
      <p class="loading-msg">
        ⏳ Cargando indicadores. Si el sistema acaba de iniciar, el primer cálculo consulta el legado, STG y el ERP y
        puede tardar unos minutos; se prepara en segundo plano y después abre al instante. Mientras tanto puedes usar las
        demás secciones.
      </p>
    }
  `,
  styles: [`
    .kpi-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
      gap: 1rem;
      margin-bottom: 2rem;
    }

    .kpi-card {
      display: flex;
      gap: 1rem;
      background: var(--color-surface);
      border: 2px solid var(--color-border);
      border-radius: var(--radius-md);
      padding: 1.25rem;
      box-shadow: var(--shadow-xs);
      transition: all var(--transition-base);
      animation: fade-in-up var(--transition-base) both;
    }

    .kpi-card:hover {
      box-shadow: var(--shadow-md);
      transform: translateY(-4px);
      border-color: var(--color-brand);
    }

    .kpi-icon {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 48px;
      height: 48px;
      border-radius: var(--radius-md);
      flex-shrink: 0;
    }

    .kpi-icon svg {
      width: 24px;
      height: 24px;
    }

    .kpi-content {
      display: flex;
      flex-direction: column;
      justify-content: center;
    }

    .kpi-value {
      display: block;
      font-size: 2rem;
      font-weight: 900;
      line-height: 1;
      margin-bottom: 0.25rem;
    }

    .kpi-card small {
      font-size: 0.75rem;
      color: var(--color-text-muted);
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.5px;
    }

    .range-note {
      background: var(--color-surface);
      border: 1px solid var(--color-border);
      border-radius: var(--radius-sm);
      padding: 0.6rem 0.9rem;
      margin: 0 0 1rem;
      font-size: 0.85rem;
      color: var(--color-text-muted);
    }

    .kpi-detail {
      font-size: 0.8rem;
      color: var(--color-text-muted);
      margin-top: 0.5rem;
    }

    .kpi-card--success .kpi-icon { background: var(--color-success-bg); color: var(--color-success); }
    .kpi-card--success .kpi-value { color: var(--color-success); }

    .kpi-card--error .kpi-icon { background: var(--color-error-bg); color: var(--color-error); }
    .kpi-card--error .kpi-value { color: var(--color-error); }

    .kpi-card--warn .kpi-icon { background: var(--color-warning-bg); color: var(--color-warning); }
    .kpi-card--warn .kpi-value { color: var(--color-warning); }

    .kpi-card--info .kpi-icon { background: var(--color-info-bg); color: var(--color-info); }
    .kpi-card--info .kpi-value { color: var(--color-info); }

    .cards-grid {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 1.25rem;
      margin-bottom: 1.5rem;
    }

    @media (max-width: 900px) {
      .cards-grid {
        grid-template-columns: 1fr;
      }
    }

    .card__title {
      display: flex;
      align-items: center;
      gap: 0.5rem;
      margin-bottom: 1rem;
      font-size: 1rem;
      font-weight: 700;
    }

    .card__title svg {
      width: 18px;
      height: 18px;
      color: var(--color-brand);
    }

    .info-block {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }

    .info-row {
      display: flex;
      justify-content: space-between;
      align-items: center;
      padding-bottom: 0.75rem;
      border-bottom: 1px solid var(--color-border);
    }

    .info-row:last-child {
      border-bottom: none;
    }

    .info-label {
      font-weight: 600;
      color: var(--color-text-muted);
      font-size: 0.875rem;
    }

    .info-value {
      font-weight: 700;
      color: var(--color-ink);
      font-size: 0.975rem;
    }

    .table--compact {
      font-size: 0.875rem;
    }

    .table--compact td {
      padding: 0.5rem 0.75rem;
    }

    .link {
      color: var(--color-brand);
      text-decoration: none;
      font-weight: 600;
      transition: opacity var(--transition-base);
    }

    .link:hover {
      opacity: 0.8;
      text-decoration: underline;
    }

    .error-text {
      color: var(--color-error);
      font-size: 0.8rem;
    }

    .card--secondary {
      grid-column: 1 / -1;
    }

    .empty-state {
      color: var(--color-success);
      font-size: 0.875rem;
      padding: 0.75rem;
      text-align: center;
    }

    .loading-msg {
      color: var(--color-text-muted);
      font-size: 0.875rem;
    }

    .error-msg {
      color: var(--color-error);
      background: var(--color-error-bg);
      border-radius: var(--radius-sm);
      padding: 0.75rem 1rem;
      font-size: 0.875rem;
      display: inline-block;
    }
  `]
})
export class DashboardComponent implements OnInit {
  private readonly dashboardService = inject(DashboardService);

  protected readonly summary = signal<DashboardSummary | null>(null);
  protected readonly error = signal<string | null>(null);

  /** Porcentaje seguro: 0 cuando el total es 0 (evita NaN/Infinity en pantalla). */
  protected percent(part: number, total: number): number {
    return total > 0 ? (part / total) * 100 : 0;
  }

  protected readonly categoryLabels = computed(() => this.summary()?.topErrorCategories.map(c => c.category) ?? []);
  protected readonly categoryCounts = computed(() => this.summary()?.topErrorCategories.map(c => c.count) ?? []);

  ngOnInit(): void {
    this.dashboardService.getSummary().subscribe({
      next: data => this.summary.set(data),
      error: err => {
        const status = err?.status;
        if (status === 401) {
          this.error.set('Su sesión expiró o no es válida. Vuelva a iniciar sesión.');
        } else if (status === 403) {
          this.error.set('No tiene permiso para ver los indicadores.');
        } else if (status === 0) {
          this.error.set('No se pudo conectar con el servidor. Verifique que el backend esté activo.');
        } else {
          this.error.set(`No se pudieron cargar los indicadores (error ${status ?? 'desconocido'}).`);
        }
      }
    });
  }
}
