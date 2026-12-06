import { Component, Input, OnInit, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  LucideSparkles,
  LucideCheck,
  LucideAlertTriangle,
  LucideInfo,
  LucideThumbsUp,
  LucideThumbsDown,
  LucideBuilding2,
  LucideUserCheck,
  LucideClock,
  LucideMail,
  LucideCircleCheck,
  LucideArrowLeftRight
} from '@lucide/angular';
import { AreaDerivation, AreaOption, DiagnosticResult, ErrorCategoryArea, IntelligentErrorPrediction } from '../../core/models';
import { InvoiceService } from '../../core/services/invoice.service';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-diagnostic-result',
  standalone: true,
  imports: [
    DatePipe,
    DecimalPipe,
    FormsModule,
    LucideSparkles,
    LucideCheck,
    LucideAlertTriangle,
    LucideInfo,
    LucideThumbsUp,
    LucideThumbsDown,
    LucideBuilding2,
    LucideUserCheck,
    LucideClock,
    LucideMail,
    LucideCircleCheck,
    LucideArrowLeftRight
  ],
  template: `
    @if (result) {
      @if (!result.hasMatch && result.category === 'NO_ERROR') {
        <p class="empty-state">No se encontraron errores de integración registrados para esta transacción.</p>
      } @else {
        <!-- SECCIÓN 1: DIAGNÓSTICO DETERMINÍSTICO POR REGLAS -->
        <div class="diagnostic-section">
          <div class="section-title">
            <span class="badge badge--rules">Nivel 1: Reglas Determinísticas</span>
            <h3>Diagnóstico por Catálogo y Reglas</h3>
          </div>

          <dl class="diagnostic">
            <dt>Error original</dt>
            <dd class="error-raw">{{ result.originalError || '-' }}</dd>
            <dt>Categoría de regla</dt>
            <dd><strong>{{ result.category }}</strong></dd>
            <dt>Descripción</dt>
            <dd>{{ result.description }}</dd>
            <dt>Causa probable</dt>
            <dd>{{ result.probableCause }}</dd>
            <dt>Acción recomendada</dt>
            <dd>{{ result.recommendedAction }}</dd>

            @if (result.suggestedArea; as area) {
              <dt>Área sugerida</dt>
              <dd class="area-item">
                <span class="area-tag">
                  <svg lucideBuilding2 aria-hidden="true"></svg>
                  <strong>{{ area.areaName }}</strong>
                </span>
                @if (area.responsibleRole) {
                  <span class="area-role">| {{ area.responsibleRole }}</span>
                }
              </dd>
            }

            <dt>Severidad</dt>
            <dd><span class="severity-tag severity-tag--{{ result.severity.toLowerCase() }}">{{ result.severity }}</span></dd>
          </dl>

          @if (!result.hasMatch) {
            <p class="diagnostic__note">
              <svg lucideInfo aria-hidden="true"></svg>
              Este error no coincide con ninguna regla predeterminada del catálogo.
            </p>
          }
        </div>

        <!-- SECCIÓN 2: CLASIFICACIÓN INTELIGENTE DE SEGUNDO NIVEL (MACHINE LEARNING) -->
        <div class="diagnostic-section ml-card">
          <div class="section-title">
            <span class="badge badge--ml">
              <svg lucideSparkles aria-hidden="true"></svg>
              Nivel 2: Machine Learning Supervisado
            </span>
            <h3>Clasificación Inteligente de Error</h3>
          </div>

          @if (intelligentPrediction; as ml) {
            @if (ml.isAvailable) {
              <div class="ml-grid">
                <div class="ml-stat">
                  <span class="ml-stat__label">Categoría sugerida</span>
                  <strong class="ml-stat__val">{{ ml.predictedCategory }}</strong>
                </div>

                <div class="ml-stat">
                  <span class="ml-stat__label">Nivel de confianza</span>
                  <strong class="ml-stat__val">{{ ml.confidence * 100 | number: '1.1-1' }} %</strong>
                </div>

                <div class="ml-stat">
                  <span class="ml-stat__label">Versión del modelo</span>
                  <span class="ml-stat__meta">{{ ml.modelVersion || 'Local ML.NET' }}</span>
                </div>

                <div class="ml-stat">
                  <span class="ml-stat__label">Estado de inferencia</span>
                  @if (ml.needsManualReview) {
                    <span class="badge badge--warning">
                      <svg lucideAlertTriangle aria-hidden="true"></svg>
                      Requiere revisión manual
                    </span>
                  } @else {
                    <span class="badge badge--success">
                      <svg lucideCheck aria-hidden="true"></svg>
                      Confianza alta
                    </span>
                  }
                </div>
              </div>

              <!-- TARJETA DESTACADA: ÁREA DE ATENCIÓN SUGERIDA (BASE DE DATOS PARAMÉTRICA) -->
              @if (ml.suggestedArea; as area) {
                <div class="suggested-area-card">
                  <div class="area-card-head">
                    <div class="area-icon-wrap">
                      <svg lucideBuilding2 aria-hidden="true"></svg>
                    </div>
                    <div>
                      <span class="area-card-caption">ÁREA INSTITUCIONAL SUGERIDA PARA ATENCIÓN</span>
                      <h4 class="area-card-title">{{ area.areaName }}</h4>
                    </div>
                  </div>

                  @if (area.description) {
                    <p class="area-card-desc">{{ area.description }}</p>
                  }

                  <div class="area-card-meta">
                    @if (area.responsibleRole) {
                      <div class="meta-pill">
                        <svg lucideUserCheck aria-hidden="true"></svg>
                        <span><strong>Responsable:</strong> {{ area.responsibleRole }}</span>
                      </div>
                    }
                    @if (area.estimatedResolutionTime) {
                      <div class="meta-pill">
                        <svg lucideClock aria-hidden="true"></svg>
                        <span><strong>Tiempo estimado:</strong> {{ area.estimatedResolutionTime }}</span>
                      </div>
                    }
                    @if (area.escalationContact) {
                      <div class="meta-pill">
                        <svg lucideMail aria-hidden="true"></svg>
                        <span><strong>Escalamiento:</strong> {{ area.escalationContact }}</span>
                      </div>
                    }
                  </div>

                  <!-- DERIVACIÓN ASISTIDA: el usuario confirma o reasigna el área sugerida -->
                  <div class="derivation">
                    @if (derivationLoading()) {
                      <p class="derivation__hint">Consultando derivación registrada...</p>
                    } @else if (derivation() && !editingDerivation()) {
                      @let d = derivation()!;
                      <div class="derivation__done" [class.derivation__done--reassigned]="!d.wasAccepted">
                        @if (d.wasAccepted) {
                          <svg lucideCircleCheck class="derivation__icon" aria-hidden="true"></svg>
                        } @else {
                          <svg lucideArrowLeftRight class="derivation__icon" aria-hidden="true"></svg>
                        }
                        <div class="derivation__info">
                          <strong>Derivado a: {{ d.finalAreaName }}</strong>
                          <span>
                            {{ d.wasAccepted ? 'Área sugerida confirmada' : 'Reasignada por el usuario (sugerida: ' + d.suggestedAreaName + ')' }}
                            · {{ d.decidedByEmail }} · {{ d.decidedAtUtc | date: 'dd/MM/yyyy HH:mm' }}
                          </span>
                          @if (d.comment) {
                            <span class="derivation__comment">Motivo: {{ d.comment }}</span>
                          }
                        </div>
                        @if (canDerive) {
                          <button type="button" class="btn btn-sm btn-outline" (click)="startChangeArea()">Modificar</button>
                        }
                      </div>
                    } @else if (canDerive) {
                      @if (!editingDerivation()) {
                        <div class="derivation__ask">
                          <span class="derivation__question">¿Derivar este error al área sugerida?</span>
                          <div class="derivation__actions">
                            <button type="button" class="btn btn-sm btn-primary" [disabled]="derivationSaving()" (click)="confirmSuggestedArea(area)">
                              <svg lucideCircleCheck aria-hidden="true"></svg>
                              Sí, confirmar área
                            </button>
                            <button type="button" class="btn btn-sm btn-outline" [disabled]="derivationSaving()" (click)="startChangeArea()">
                              <svg lucideArrowLeftRight aria-hidden="true"></svg>
                              Cambiar área
                            </button>
                          </div>
                        </div>
                      } @else {
                        <div class="derivation__form">
                          <label class="derivation__field">
                            <span>Área responsable</span>
                            <select [(ngModel)]="selectedAreaName" [disabled]="areaOptions().length === 0">
                              <option value="" disabled>{{ areaOptions().length === 0 ? 'Cargando áreas...' : 'Seleccione un área' }}</option>
                              @for (option of areaOptions(); track option.areaName) {
                                <option [value]="option.areaName">{{ option.areaName }}{{ option.areaName === area.areaName ? ' (sugerida)' : '' }}</option>
                              }
                            </select>
                          </label>
                          @if (selectedAreaOption(); as opt) {
                            @if (opt.responsibleRole || opt.escalationContact) {
                              <p class="derivation__hint">{{ opt.responsibleRole }}{{ opt.responsibleRole && opt.escalationContact ? ' · ' : '' }}{{ opt.escalationContact }}</p>
                            }
                          }
                          <label class="derivation__field">
                            <span>Motivo del cambio (opcional)</span>
                            <textarea rows="2" maxlength="500" [(ngModel)]="derivationComment" placeholder="Ej.: el error corresponde a la configuración del cliente, no al ítem"></textarea>
                          </label>
                          <div class="derivation__actions">
                            <button type="button" class="btn btn-sm btn-primary" [disabled]="!selectedAreaName || derivationSaving()" (click)="saveChangedArea(area)">
                              {{ derivationSaving() ? 'Guardando...' : 'Guardar derivación' }}
                            </button>
                            <button type="button" class="btn btn-sm btn-outline" [disabled]="derivationSaving()" (click)="cancelChangeArea()">Cancelar</button>
                          </div>
                        </div>
                      }
                    } @else {
                      <p class="derivation__hint">Derivación pendiente de confirmación por un Administrador o Usuario.</p>
                    }
                    @if (derivationError(); as err) {
                      <p class="derivation__error">{{ err }}</p>
                    }
                  </div>
                </div>
              }

              <!-- Comparación de Concordancia Regla vs ML -->
              <div class="concordance-box" [class.concordance-box--match]="result.hasMatch && result.category === ml.predictedCategory" [class.concordance-box--diff]="result.hasMatch && result.category !== ml.predictedCategory">
                @if (result.hasMatch && result.category === ml.predictedCategory) {
                  <p><strong>Concordancia alta:</strong> El catálogo de reglas determinísticas y el modelo de Machine Learning coinciden en la categoría <code>{{ ml.predictedCategory }}</code>.</p>
                } @else if (result.hasMatch && result.category !== ml.predictedCategory) {
                  <p><strong>Discrepancia detectada:</strong> La regla determinística asigna <code>{{ result.category }}</code> pero el modelo ML estima <code>{{ ml.predictedCategory }}</code> con {{ ml.confidence * 100 | number: '1.1-1' }}% de confianza. Se recomienda revisión manual por el analista.</p>
                } @else {
                  <p><strong>Asistencia inteligente:</strong> El error no poseía regla en catálogo; el modelo clasifica automáticamente como <code>{{ ml.predictedCategory }}</code>.</p>
                }
              </div>

              <!-- Top Predicciones Alternativas -->
              @if (ml.topPredictions.length > 1) {
                <div class="top-predictions">
                  <span class="top-predictions__title">Distribución de categorías candidatas (Top-K):</span>
                  <div class="top-predictions__list">
                    @for (item of ml.topPredictions; track item.category) {
                      <div class="top-prediction-item">
                        <span class="top-prediction-item__cat">{{ item.category }}</span>
                        <div class="top-prediction-item__bar-wrap">
                          <div class="top-prediction-item__bar" [style.width.%]="item.confidence * 100"></div>
                        </div>
                        <span class="top-prediction-item__score">{{ item.confidence * 100 | number: '1.1-1' }}%</span>
                      </div>
                    }
                  </div>
                </div>
              }

              <!-- Retroalimentación Humana / Human Feedback -->
              <div class="feedback-box">
                <span class="feedback-title">¿La categoría predicha es correcta?</span>
                <div class="feedback-actions">
                  <button type="button" class="btn btn-sm btn-outline" [disabled]="feedbackSent()" (click)="submitFeedback(true)">
                    <svg lucideThumbsUp aria-hidden="true"></svg>
                    Correcta
                  </button>
                  <button type="button" class="btn btn-sm btn-outline" [disabled]="feedbackSent()" (click)="showCorrectionInput.set(true)">
                    <svg lucideThumbsDown aria-hidden="true"></svg>
                    Incorrecta
                  </button>
                </div>

                @if (showCorrectionInput() && !feedbackSent()) {
                  <div class="correction-form">
                    <input type="text" [(ngModel)]="correctedCategory" placeholder="Categoría correcta (ej: ITEM_MAPPING)" class="input-correction" />
                    <button type="button" class="btn btn-sm btn-primary" (click)="submitFeedback(false)">Registrar Corrección</button>
                  </div>
                }

                @if (feedbackSent()) {
                  <p class="feedback-success">
                    <svg lucideCheck aria-hidden="true"></svg>
                    Retroalimentación registrada en la bitácora de auditoría.
                  </p>
                }
              </div>

              <p class="ml-disclaimer">
                Nota: La clasificación por Machine Learning es un componente consultivo y experimental de apoyo. La determinación del estado final de la factura continúa siendo 100% determinística; el área de atención la confirma el usuario.
              </p>
            } @else {
              <p class="empty-state-discreet">
                <svg lucideInfo aria-hidden="true"></svg>
                Clasificación inteligente no disponible: {{ ml.reason || 'El modelo ML no se encuentra activo o no hay error registrado.' }}
              </p>
            }
          } @else {
            <p class="empty-state-discreet">Consultando modelo de clasificación inteligente...</p>
          }
        </div>
      }
    }
  `,
  styles: [`
    .diagnostic-section {
      background: var(--color-surface, #fff);
      border: 1px solid var(--color-border, #e2e8f0);
      border-radius: var(--radius-md, 8px);
      padding: 1.25rem 1.5rem;
      margin-bottom: 1.25rem;
    }
    .section-title {
      display: flex;
      align-items: center;
      gap: 0.75rem;
      margin-bottom: 1rem;
      flex-wrap: wrap;
    }
    .section-title h3 {
      margin: 0;
      font-size: 1.05rem;
      font-weight: 700;
      color: var(--color-text, #1e293b);
    }
    .badge {
      display: inline-flex;
      align-items: center;
      gap: 0.35rem;
      padding: 0.25rem 0.6rem;
      border-radius: 9999px;
      font-size: 0.75rem;
      font-weight: 600;
    }
    .badge svg { width: 14px; height: 14px; }
    .badge--rules { background: #e0e7ff; color: #3730a3; }
    .badge--ml { background: #fdf4ff; color: #86198f; border: 1px solid #f0abfc; }
    .badge--success { background: #dcfce7; color: #166534; }
    .badge--warning { background: #fef3c7; color: #92400e; }

    .diagnostic {
      display: grid;
      grid-template-columns: 200px 1fr;
      row-gap: 0.6rem;
      column-gap: 1.2rem;
      font-size: 0.875rem;
    }
    .diagnostic dt { font-weight: 700; color: var(--color-text-muted, #64748b); }
    .diagnostic dd { margin: 0; color: var(--color-text, #0f172a); }
    .error-raw {
      font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
      font-size: 0.8125rem;
      background: var(--color-bg-subtle, #f8fafc);
      padding: 0.4rem 0.6rem;
      border-radius: 4px;
      word-break: break-all;
    }

    .area-item { display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; }
    .area-tag {
      display: inline-flex;
      align-items: center;
      gap: 0.35rem;
      background: #eff6ff;
      color: #1e40af;
      padding: 0.15rem 0.55rem;
      border-radius: 4px;
      font-size: 0.8125rem;
      border: 1px solid #bfdbfe;
    }
    .area-tag svg { width: 14px; height: 14px; }
    .area-role { color: #64748b; font-size: 0.8125rem; }

    .severity-tag {
      padding: 0.15rem 0.5rem;
      border-radius: 4px;
      font-size: 0.75rem;
      font-weight: 600;
    }
    .severity-tag--low { background: #f1f5f9; color: #475569; }
    .severity-tag--medium { background: #fef3c7; color: #92400e; }
    .severity-tag--high { background: #ffedd5; color: #9a3412; }
    .severity-tag--critical { background: #fee2e2; color: #991b1b; }

    .diagnostic__note {
      display: flex;
      align-items: center;
      gap: 0.5rem;
      margin-top: 1rem;
      font-size: 0.8125rem;
      color: var(--color-warning, #d97706);
      background: var(--color-warning-bg, #fffbeb);
      padding: 0.65rem 0.85rem;
      border-radius: var(--radius-sm, 6px);
    }
    .diagnostic__note svg { width: 16px; height: 16px; flex-shrink: 0; }

    /* ML Card Styles */
    .ml-card {
      border-left: 4px solid #a855f7;
      background: linear-gradient(180deg, #ffffff 0%, #faf5ff 100%);
    }
    .ml-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(170px, 1fr));
      gap: 1rem;
      margin-bottom: 1rem;
      background: #fff;
      padding: 1rem;
      border-radius: 6px;
      border: 1px solid #f3e8ff;
    }
    .ml-stat { display: flex; flex-direction: column; gap: 0.25rem; }
    .ml-stat__label { font-size: 0.75rem; color: #64748b; font-weight: 600; text-transform: uppercase; }
    .ml-stat__val { font-size: 1.15rem; color: #1e1b4b; font-weight: 700; }
    .ml-stat__meta { font-size: 0.8125rem; color: #64748b; font-family: monospace; }

    /* Tarjeta de Área Sugerida */
    .suggested-area-card {
      background: #ffffff;
      border: 1px solid #e0e7ff;
      border-left: 4px solid #3b82f6;
      border-radius: 6px;
      padding: 0.9rem 1.1rem;
      margin-bottom: 1rem;
    }
    .area-card-head { display: flex; align-items: center; gap: 0.65rem; margin-bottom: 0.4rem; }
    .area-icon-wrap {
      width: 32px;
      height: 32px;
      border-radius: 6px;
      background: #eff6ff;
      color: #2563eb;
      display: flex;
      align-items: center;
      justify-content: center;
    }
    .area-icon-wrap svg { width: 18px; height: 18px; }
    .area-card-caption { font-size: 0.6875rem; font-weight: 700; color: #64748b; letter-spacing: 0.5px; }
    .area-card-title { margin: 0; font-size: 1rem; font-weight: 700; color: #1e3a8a; }
    .area-card-desc { font-size: 0.8125rem; color: #334155; margin: 0 0 0.6rem 0; line-height: 1.4; }
    .area-card-meta { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .meta-pill {
      display: inline-flex;
      align-items: center;
      gap: 0.35rem;
      font-size: 0.75rem;
      background: #f8fafc;
      border: 1px solid #e2e8f0;
      padding: 0.2rem 0.5rem;
      border-radius: 4px;
      color: #475569;
    }
    .meta-pill svg { width: 13px; height: 13px; color: #3b82f6; }

    /* Derivación asistida */
    .derivation { margin-top: 0.85rem; padding-top: 0.75rem; border-top: 1px dashed #e0e7ff; }
    .derivation__ask { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; flex-wrap: wrap; }
    .derivation__question { font-size: 0.84rem; font-weight: 600; color: #1e3a8a; }
    .derivation__actions { display: flex; gap: 0.5rem; flex-wrap: wrap; }
    .derivation__actions .btn svg { width: 14px; height: 14px; }
    .derivation__form { display: flex; flex-direction: column; gap: 0.6rem; max-width: 520px; }
    .derivation__field { display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.78rem; font-weight: 600; color: #475569; }
    .derivation__field select,
    .derivation__field textarea {
      font: inherit; font-weight: 400; font-size: 0.84rem; color: #0f172a;
      padding: 0.4rem 0.6rem; border: 1px solid #cbd5e1; border-radius: 4px; background: #fff; width: 100%;
    }
    .derivation__field textarea { resize: vertical; }
    .derivation__done {
      display: flex; align-items: flex-start; gap: 0.6rem;
      background: #f0fdf4; border: 1px solid #bbf7d0; color: #166534;
      border-radius: 6px; padding: 0.6rem 0.8rem;
    }
    .derivation__done--reassigned { background: #eff6ff; border-color: #bfdbfe; color: #1e40af; }
    .derivation__icon { width: 18px; height: 18px; flex-shrink: 0; margin-top: 0.1rem; }
    .derivation__info { display: flex; flex-direction: column; gap: 0.15rem; flex: 1; min-width: 0; font-size: 0.8rem; }
    .derivation__info strong { font-size: 0.875rem; }
    .derivation__comment { font-style: italic; color: #475569; }
    .derivation__hint { font-size: 0.78rem; color: #64748b; margin: 0; }
    .derivation__error { font-size: 0.8rem; color: #b91c1c; margin: 0.5rem 0 0; }

    .concordance-box {
      font-size: 0.84rem;
      padding: 0.75rem 1rem;
      border-radius: 6px;
      margin-bottom: 1rem;
      background: #f1f5f9;
      color: #334155;
    }
    .concordance-box p { margin: 0; }
    .concordance-box code { background: rgba(0,0,0,0.06); padding: 0.15rem 0.35rem; border-radius: 3px; font-weight: 600; }
    .concordance-box--match { background: #f0fdf4; color: #166534; border: 1px solid #bbf7d0; }
    .concordance-box--diff { background: #fffbeb; color: #92400e; border: 1px solid #fde68a; }

    .top-predictions {
      margin-bottom: 1rem;
      background: #fff;
      padding: 0.85rem 1rem;
      border-radius: 6px;
      border: 1px solid #f3e8ff;
    }
    .top-predictions__title { font-size: 0.75rem; font-weight: 700; color: #64748b; text-transform: uppercase; display: block; margin-bottom: 0.6rem; }
    .top-predictions__list { display: flex; flex-direction: column; gap: 0.45rem; }
    .top-prediction-item { display: grid; grid-template-columns: 160px 1fr 50px; align-items: center; gap: 0.75rem; font-size: 0.8125rem; }
    .top-prediction-item__cat { font-weight: 600; color: #334155; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .top-prediction-item__bar-wrap { height: 8px; background: #f1f5f9; border-radius: 4px; overflow: hidden; }
    .top-prediction-item__bar { height: 100%; background: linear-gradient(90deg, #c084fc, #9333ea); border-radius: 4px; }
    .top-prediction-item__score { font-weight: 700; color: #475569; text-align: right; }

    .feedback-box {
      margin-top: 1rem;
      padding-top: 0.85rem;
      border-top: 1px dashed #e2e8f0;
      display: flex;
      flex-direction: column;
      gap: 0.6rem;
    }
    .feedback-title { font-size: 0.8125rem; font-weight: 600; color: #475569; }
    .feedback-actions { display: flex; gap: 0.5rem; align-items: center; }
    .btn-sm { padding: 0.35rem 0.75rem; font-size: 0.78125rem; }
    .btn-outline { background: #fff; border: 1px solid #cbd5e1; color: #334155; border-radius: 4px; display: inline-flex; align-items: center; gap: 0.35rem; cursor: pointer; }
    .btn-outline:hover:not(:disabled) { background: #f8fafc; border-color: #94a3b8; }
    .btn-outline svg { width: 14px; height: 14px; }
    .correction-form { display: flex; gap: 0.5rem; align-items: center; margin-top: 0.4rem; }
    .input-correction { padding: 0.35rem 0.65rem; font-size: 0.8125rem; border: 1px solid #cbd5e1; border-radius: 4px; width: 260px; }
    .feedback-success { color: #166534; font-size: 0.8125rem; font-weight: 600; display: flex; align-items: center; gap: 0.35rem; margin: 0; }
    .feedback-success svg { width: 16px; height: 16px; }

    .ml-disclaimer {
      font-size: 0.75rem;
      color: #94a3b8;
      margin-top: 0.85rem;
      margin-bottom: 0;
      line-height: 1.4;
    }
    .empty-state-discreet {
      font-size: 0.8125rem;
      color: #64748b;
      display: flex;
      align-items: center;
      gap: 0.4rem;
      margin: 0;
    }
    .empty-state-discreet svg { width: 16px; height: 16px; }
  `]
})
export class DiagnosticResultComponent implements OnInit {
  private readonly invoiceService = inject(InvoiceService);
  private readonly auth = inject(AuthService);

  /** Solo Administrador y Usuario registran la derivación; el Auditor la consulta. */
  protected readonly canDerive = this.auth.hasRole('Administrador', 'Usuario');

  @Input() result: DiagnosticResult | null = null;
  @Input() intelligentPrediction: IntelligentErrorPrediction | null = null;
  @Input() legacySystemCode = '';
  @Input() businessUnitCode = '';
  @Input() documentNumber = '';

  protected readonly showCorrectionInput = signal(false);
  protected readonly feedbackSent = signal(false);
  protected correctedCategory = '';

  protected readonly derivation = signal<AreaDerivation | null>(null);
  protected readonly derivationLoading = signal(true);
  protected readonly derivationSaving = signal(false);
  protected readonly derivationError = signal<string | null>(null);
  protected readonly editingDerivation = signal(false);
  protected readonly areaOptions = signal<AreaOption[]>([]);
  protected selectedAreaName = '';
  protected derivationComment = '';

  ngOnInit(): void {
    if (!this.legacySystemCode || !this.businessUnitCode || !this.documentNumber) {
      this.derivationLoading.set(false);
      return;
    }

    this.invoiceService.getAreaDerivation(this.legacySystemCode, this.businessUnitCode, this.documentNumber)
      .subscribe({
        next: d => {
          this.derivation.set(d ?? null);
          this.derivationLoading.set(false);
        },
        error: () => this.derivationLoading.set(false)
      });
  }

  protected selectedAreaOption(): AreaOption | undefined {
    return this.areaOptions().find(o => o.areaName === this.selectedAreaName);
  }

  protected confirmSuggestedArea(area: ErrorCategoryArea): void {
    this.saveDerivation(area, area.areaName, undefined);
  }

  protected startChangeArea(): void {
    this.derivationError.set(null);
    this.selectedAreaName = this.derivation()?.finalAreaName ?? '';
    this.derivationComment = this.derivation()?.comment ?? '';
    this.editingDerivation.set(true);

    if (this.areaOptions().length === 0) {
      this.invoiceService.getAreaOptions().subscribe({
        next: options => this.areaOptions.set(options),
        error: () => this.derivationError.set('No se pudo cargar el catálogo de áreas.')
      });
    }
  }

  protected cancelChangeArea(): void {
    this.editingDerivation.set(false);
    this.derivationError.set(null);
  }

  protected saveChangedArea(area: ErrorCategoryArea): void {
    if (!this.selectedAreaName) return;
    this.saveDerivation(area, this.selectedAreaName, this.derivationComment.trim() || undefined);
  }

  private saveDerivation(area: ErrorCategoryArea, finalAreaName: string, comment: string | undefined): void {
    const ml = this.intelligentPrediction;
    this.derivationSaving.set(true);
    this.derivationError.set(null);

    this.invoiceService.saveAreaDerivation(this.legacySystemCode, this.businessUnitCode, this.documentNumber, {
      predictedCategory: ml?.predictedCategory,
      confidence: ml?.confidence,
      modelVersion: ml?.modelVersion,
      suggestedAreaName: area.areaName,
      finalAreaName,
      comment
    }).subscribe({
      next: saved => {
        this.derivation.set(saved);
        this.editingDerivation.set(false);
        this.derivationSaving.set(false);
      },
      error: () => {
        this.derivationError.set('No se pudo registrar la derivación. Intente nuevamente.');
        this.derivationSaving.set(false);
      }
    });
  }

  protected submitFeedback(wasCorrect: boolean): void {
    if (!this.intelligentPrediction) return;

    const feedback = {
      modelVersion: this.intelligentPrediction.modelVersion,
      predictedCategory: this.intelligentPrediction.predictedCategory,
      confidence: this.intelligentPrediction.confidence,
      wasCorrect,
      correctedCategory: wasCorrect ? undefined : (this.correctedCategory.trim() || 'INCORRECTO_NO_ESPECIFICADO')
    };

    this.invoiceService.sendIntelligentFeedback(this.legacySystemCode, this.businessUnitCode, this.documentNumber, feedback)
      .subscribe({
        next: () => {
          this.feedbackSent.set(true);
          this.showCorrectionInput.set(false);
        },
        error: () => {
          this.feedbackSent.set(true);
        }
      });
  }
}
