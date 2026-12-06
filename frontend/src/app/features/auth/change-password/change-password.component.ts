import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { LucideKeyRound, LucideEye, LucideEyeOff } from '@lucide/angular';
import { AuthService } from '../../../core/auth/auth.service';

/**
 * Cambio de contraseña. Es obligatorio (no se puede omitir) cuando el usuario tiene una contraseña
 * temporal asignada por el administrador (alta inicial o restablecimiento); en ese caso el guard de
 * autenticación redirige aquí antes de permitir cualquier otra pantalla.
 */
@Component({
  selector: 'app-change-password',
  standalone: true,
  imports: [ReactiveFormsModule, LucideKeyRound, LucideEye, LucideEyeOff],
  template: `
    <div class="change-password-page">
      <form class="card change-password-card" [formGroup]="form" (ngSubmit)="submit()">
        <div class="change-password-card__icon">
          <svg lucideKeyRound aria-hidden="true"></svg>
        </div>
        <h1 class="page-title">Cambiar contraseña</h1>
        @if (mustChangePassword) {
          <p class="page-subtitle">
            Su contraseña es temporal. Debe establecer una nueva contraseña antes de continuar usando el sistema.
          </p>
        }

        <div class="form-field">
          <label for="currentPassword">Contraseña actual</label>
          <div class="input-with-icon">
            <input id="currentPassword" [type]="showCurrent() ? 'text' : 'password'" formControlName="currentPassword" autocomplete="current-password" />
            <button type="button" class="input-with-icon__toggle" (click)="showCurrent.set(!showCurrent())">
              @if (showCurrent()) { <svg lucideEyeOff aria-hidden="true"></svg> } @else { <svg lucideEye aria-hidden="true"></svg> }
            </button>
          </div>
        </div>

        <div class="form-field">
          <label for="newPassword">Nueva contraseña</label>
          <div class="input-with-icon">
            <input id="newPassword" [type]="showNew() ? 'text' : 'password'" formControlName="newPassword" autocomplete="new-password" />
            <button type="button" class="input-with-icon__toggle" (click)="showNew.set(!showNew())">
              @if (showNew()) { <svg lucideEyeOff aria-hidden="true"></svg> } @else { <svg lucideEye aria-hidden="true"></svg> }
            </button>
          </div>
        </div>

        <div class="form-field">
          <label for="confirmNewPassword">Confirmar nueva contraseña</label>
          <div class="input-with-icon">
            <input id="confirmNewPassword" [type]="showConfirm() ? 'text' : 'password'" formControlName="confirmNewPassword" autocomplete="new-password" />
            <button type="button" class="input-with-icon__toggle" (click)="showConfirm.set(!showConfirm())">
              @if (showConfirm()) { <svg lucideEyeOff aria-hidden="true"></svg> } @else { <svg lucideEye aria-hidden="true"></svg> }
            </button>
          </div>
        </div>

        <p class="change-password-card__hint">
          Mínimo 10 caracteres, con mayúsculas, minúsculas, números y al menos un símbolo.
        </p>

        @if (errorMessage()) {
          <p class="change-password-card__error">{{ errorMessage() }}</p>
        }

        <div class="change-password-card__actions">
          @if (!mustChangePassword) {
            <button type="button" class="btn" (click)="cancel()">Cancelar</button>
          }
          <button type="submit" class="btn btn-primary" [disabled]="form.invalid || submitting()">
            {{ submitting() ? 'Guardando...' : 'Guardar nueva contraseña' }}
          </button>
        </div>
      </form>
    </div>
  `,
  styles: [`
    .change-password-page { display: flex; align-items: center; justify-content: center; min-height: 100vh; padding: 1.5rem; background: var(--color-bg); }
    .change-password-card { width: 100%; max-width: 440px; }
    .change-password-card__icon {
      display: inline-flex; align-items: center; justify-content: center;
      width: 48px; height: 48px; border-radius: var(--radius-md);
      background: var(--color-brand-light); color: var(--color-brand); margin-bottom: 0.75rem;
    }
    .change-password-card__icon svg { width: 22px; height: 22px; }
    .change-password-card__hint { font-size: 0.75rem; color: var(--color-text-subtle); margin: 0; }
    .change-password-card__error {
      color: var(--color-error); background: var(--color-error-bg); border-radius: var(--radius-sm);
      padding: 0.5rem 0.7rem; font-size: 0.8125rem; margin: 0;
    }
    .change-password-card__actions { display: flex; justify-content: flex-end; gap: 0.5rem; margin-top: 0.5rem; }

    .input-with-icon { position: relative; display: flex; align-items: center; }
    .input-with-icon input { width: 100%; padding-right: 2.5rem; }
    .input-with-icon__toggle {
      position: absolute; right: 0.35rem; top: 50%; transform: translateY(-50%);
      display: inline-flex; align-items: center; justify-content: center;
      width: 1.9rem; height: 1.9rem; border: none; border-radius: var(--radius-sm); background: transparent;
      color: var(--color-text-subtle); cursor: pointer; padding: 0; z-index: 2;
    }
    .input-with-icon__toggle svg { width: 16px; height: 16px; pointer-events: none; }
    .input-with-icon__toggle:hover { color: var(--color-brand); background: var(--color-brand-light); }
  `]
})
export class ChangePasswordComponent {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly mustChangePassword = this.authService.mustChangePassword();
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly showCurrent = signal(false);
  protected readonly showNew = signal(false);
  protected readonly showConfirm = signal(false);

  protected readonly form = this.fb.nonNullable.group({
    currentPassword: ['', Validators.required],
    newPassword: ['', [Validators.required, Validators.minLength(10)]],
    confirmNewPassword: ['', Validators.required]
  });

  async submit(): Promise<void> {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    const { newPassword, confirmNewPassword } = this.form.getRawValue();
    if (newPassword !== confirmNewPassword) {
      this.errorMessage.set('La confirmación de la nueva contraseña no coincide.');
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    try {
      await this.authService.changePassword(this.form.getRawValue());
      await this.router.navigateByUrl('/dashboard');
    } catch (error) {
      this.errorMessage.set(this.extractErrorMessage(error));
    } finally {
      this.submitting.set(false);
    }
  }

  cancel(): void {
    this.router.navigateByUrl('/dashboard');
  }

  private extractErrorMessage(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      return error.error?.detail ?? error.error?.title ?? 'No se pudo cambiar la contraseña.';
    }
    return 'Ocurrió un error inesperado al cambiar la contraseña.';
  }
}
