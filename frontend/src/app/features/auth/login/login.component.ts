import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router } from '@angular/router';
import { LucideMail, LucideLock, LucideEye, LucideEyeOff, LucideShieldCheck } from '@lucide/angular';
import { AuthService } from '../../../core/auth/auth.service';

/** Pantalla de inicio de sesión local (Fase 1.2). No existe autorregistro pública. */
@Component({
  selector: 'app-login',
  standalone: true,
  imports: [ReactiveFormsModule, LucideMail, LucideLock, LucideEye, LucideEyeOff, LucideShieldCheck],
  template: `
    <div class="login-page">
      <div class="login-page__decor" aria-hidden="true"></div>
      <form class="login-card" [formGroup]="form" (ngSubmit)="submit()">
        <div class="login-card__brand">
          <span class="login-card__brand-mark">CxC</span>
        </div>
        <h1 class="login-card__title">Trazabilidad y Conciliación de Cuentas por Cobrar</h1>
        <p class="login-card__subtitle">Ingrese con su cuenta institucional (&#64;example.com)</p>

        <div class="form-field">
          <label for="email">Correo institucional</label>
          <div class="input-with-icon">
            <svg lucideMail aria-hidden="true"></svg>
            <input id="email" type="email" formControlName="email" autocomplete="username" placeholder="usuario@example.com" />
          </div>
        </div>

        <div class="form-field">
          <label for="password">Contraseña</label>
          <div class="input-with-icon">
            <svg lucideLock aria-hidden="true"></svg>
            <input id="password" [type]="showPassword() ? 'text' : 'password'" formControlName="password" autocomplete="current-password" />
            <button type="button" class="input-with-icon__toggle" (click)="showPassword.set(!showPassword())" [attr.aria-label]="showPassword() ? 'Ocultar contraseña' : 'Mostrar contraseña'">
              @if (showPassword()) {
                <svg lucideEyeOff aria-hidden="true"></svg>
              } @else {
                <svg lucideEye aria-hidden="true"></svg>
              }
            </button>
          </div>
        </div>

        @if (errorMessage()) {
          <p class="login-card__error">{{ errorMessage() }}</p>
        }

        <button type="submit" class="btn btn-primary login-card__submit" [disabled]="form.invalid || submitting()">
          {{ submitting() ? 'Ingresando...' : 'Ingresar' }}
        </button>

        <p class="login-card__hint">
          <svg lucideShieldCheck aria-hidden="true"></svg>
          No existe registro de cuentas: solicite acceso al administrador del módulo.
        </p>
      </form>
    </div>
  `,
  styles: [`
    .login-page {
      position: relative;
      display: flex; align-items: center; justify-content: center; min-height: 100vh;
      background: var(--color-brand-gradient);
      overflow: hidden;
      padding: 1.5rem;
    }
    .login-page__decor {
      position: absolute; inset: 0;
      background-image:
        radial-gradient(circle at 12% 18%, rgba(255,255,255,0.16) 0, transparent 40%),
        radial-gradient(circle at 85% 82%, rgba(255,255,255,0.14) 0, transparent 45%);
    }
    .login-card {
      position: relative;
      width: 100%; max-width: 380px; background: var(--color-surface); border-radius: var(--radius-lg);
      padding: 2.25rem 2rem 1.75rem; display: flex; flex-direction: column; gap: 1.1rem;
      box-shadow: var(--shadow-lg);
      animation: fade-in-up var(--transition-base) both;
    }
    .login-card__brand { display: flex; justify-content: center; margin-bottom: -0.25rem; }
    .login-card__brand-mark {
      display: inline-flex; align-items: center; justify-content: center;
      width: 56px; height: 56px; border-radius: var(--radius-md);
      background: var(--color-brand-gradient); color: #fff; font-weight: 800; font-size: 1.15rem;
      letter-spacing: 0.03em; box-shadow: var(--shadow-md);
    }
    .login-card__title { font-size: 1.0625rem; font-weight: 700; margin: 0; color: var(--color-ink); text-align: center; }
    .login-card__subtitle { font-size: 0.8125rem; color: var(--color-text-muted); margin: -0.6rem 0 0; text-align: center; }
    .login-card__error {
      color: var(--color-error); background: var(--color-error-bg); border-radius: var(--radius-sm);
      padding: 0.5rem 0.7rem; font-size: 0.8125rem; margin: 0;
    }
    .login-card__submit { justify-content: center; padding: 0.65rem; font-size: 0.875rem; margin-top: 0.15rem; }
    .login-card__hint {
      display: flex; align-items: center; gap: 0.4rem;
      font-size: 0.75rem; color: var(--color-text-subtle); text-align: center; margin: 0;
    }
    .login-card__hint svg { width: 15px; height: 15px; flex-shrink: 0; }

    .input-with-icon { position: relative; display: flex; align-items: center; width: 100%; }
    .input-with-icon svg:first-child {
      position: absolute; left: 0.7rem; width: 16px; height: 16px; color: var(--color-text-subtle); pointer-events: none; z-index: 1;
    }
    .input-with-icon input { width: 100%; padding-left: 2.4rem; padding-right: 2.5rem; }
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
export class LoginComponent {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly showPassword = signal(false);

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required]
  });

  async submit(): Promise<void> {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    try {
      const response = await this.authService.login(this.form.getRawValue());
      const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
      const destination = response.mustChangePassword ? '/cambiar-contrasena' : returnUrl || '/dashboard';
      await this.router.navigateByUrl(destination);
    } catch (error) {
      this.errorMessage.set(this.extractErrorMessage(error));
    } finally {
      this.submitting.set(false);
    }
  }

  private extractErrorMessage(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      return error.error?.detail ?? error.error?.title ?? 'Credenciales inválidas.';
    }
    return 'Ocurrió un error inesperado al iniciar sesión.';
  }
}
