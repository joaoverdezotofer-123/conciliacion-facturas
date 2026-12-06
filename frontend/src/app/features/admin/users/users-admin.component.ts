import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { LucideUserPlus, LucidePower, LucideKeyRound, LucideUsers } from '@lucide/angular';
import { UserAdminService } from '../../../core/services/user-admin.service';
import { ApplicationRole, TempPasswordResponse, UserSummary } from '../../../core/models';

/**
 * Administración de usuarios (solo Administrador). Alta de cuentas con contraseña temporal (no existe
 * autorregistro pública), activación/desactivación, cambio de rol y restablecimiento de contraseña.
 * La contraseña temporal generada se muestra UNA sola vez en pantalla: el administrador debe
 * comunicarla al usuario por un canal seguro fuera de la aplicación (no queda registrada en ningún lugar).
 */
@Component({
  selector: 'app-users-admin',
  standalone: true,
  imports: [ReactiveFormsModule, DatePipe, LucideUserPlus, LucidePower, LucideKeyRound, LucideUsers],
  template: `
    <h1 class="page-title"><svg lucideUsers class="title-icon" aria-hidden="true"></svg> Administración de usuarios</h1>
    <p class="page-subtitle">
      Solo se permiten correos del dominio institucional. No existe registro público: toda cuenta se crea aquí.
    </p>

    @if (tempPassword()) {
      <div class="card temp-password-alert">
        <p><strong>Cuenta lista para {{ tempPassword()!.email }}</strong></p>
        <p>Contraseña temporal (comuníquela por un canal seguro, no volverá a mostrarse):</p>
        <code class="temp-password-alert__code">{{ tempPassword()!.temporaryPassword }}</code>
        <button type="button" class="btn" (click)="tempPassword.set(null)">Entendido</button>
      </div>
    }

    <div class="card">
      <p class="card__title">Nuevo usuario</p>
      <form [formGroup]="createForm" (ngSubmit)="createUser()" class="form-grid">
        <div class="form-field">
          <label for="newEmail">Correo institucional</label>
          <input id="newEmail" type="email" formControlName="email" placeholder="usuario@example.com" />
        </div>
        <div class="form-field">
          <label for="newRole">Rol</label>
          <select id="newRole" formControlName="role">
            <option value="Usuario">Usuario</option>
            <option value="Auditor">Auditor</option>
            <option value="Administrador">Administrador</option>
          </select>
        </div>
        <div class="form-field">
          <label>&nbsp;</label>
          <button type="submit" class="btn btn-primary" [disabled]="createForm.invalid || creating()">
            <svg lucideUserPlus aria-hidden="true"></svg>
            {{ creating() ? 'Creando...' : 'Crear usuario' }}
          </button>
        </div>
      </form>
      @if (createErrorMessage()) {
        <p class="users-admin__error">{{ createErrorMessage() }}</p>
      }
    </div>

    <div class="card">
      @if (users().length === 0) {
        <p class="empty-state">No hay usuarios registrados todavía.</p>
      } @else {
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>Correo</th><th>Rol</th><th>Estado</th><th>Debe cambiar contraseña</th>
                <th>Creado</th><th>Último ingreso</th><th>Acciones</th>
              </tr>
            </thead>
            <tbody>
              @for (user of users(); track user.id) {
                <tr>
                  <td>{{ user.email }}</td>
                  <td><span class="role-chip" [class]="'role-chip--' + user.role.toLowerCase()">{{ user.role }}</span></td>
                  <td>
                    <span class="status-chip" [class.status-chip--on]="user.isActive" [class.status-chip--off]="!user.isActive">
                      {{ user.isActive ? 'Activo' : 'Inactivo' }}
                    </span>
                  </td>
                  <td>{{ user.mustChangePassword ? 'Sí' : 'No' }}</td>
                  <td>{{ user.createdAtUtc | date: 'short' }}</td>
                  <td>{{ user.lastLoginAtUtc ? (user.lastLoginAtUtc | date: 'short') : 'Nunca' }}</td>
                  <td class="users-admin__actions">
                    <button type="button" class="btn" (click)="toggleActive(user)">
                      <svg lucidePower aria-hidden="true"></svg>
                      {{ user.isActive ? 'Desactivar' : 'Activar' }}
                    </button>
                    <button type="button" class="btn" (click)="resetPassword(user)">
                      <svg lucideKeyRound aria-hidden="true"></svg>
                      Restablecer contraseña
                    </button>
                  </td>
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
    .temp-password-alert { border-color: var(--color-brand); background: var(--color-brand-light); }
    .temp-password-alert__code {
      display: block; font-size: 1rem; font-weight: 700; letter-spacing: 0.05em;
      background: #fff; border: 1px dashed var(--color-brand); border-radius: var(--radius-sm); padding: 0.5rem 0.75rem;
      margin: 0.5rem 0; width: fit-content;
    }
    .users-admin__actions { display: flex; gap: 0.4rem; white-space: nowrap; }
    .users-admin__error {
      color: var(--color-error); background: var(--color-error-bg); border-radius: var(--radius-sm);
      padding: 0.5rem 0.7rem; font-size: 0.8125rem; margin: 0.5rem 0 0;
    }
    .role-chip {
      display: inline-block; padding: 0.2rem 0.6rem; border-radius: var(--radius-pill);
      font-size: 0.75rem; font-weight: 700; text-transform: uppercase; letter-spacing: 0.02em;
    }
    .role-chip--administrador { background: var(--color-brand-light); color: var(--color-brand); }
    .role-chip--usuario { background: var(--color-info-bg); color: var(--color-info); }
    .role-chip--auditor { background: var(--color-warning-bg); color: var(--color-warning); }
    .status-chip { display: inline-block; padding: 0.2rem 0.6rem; border-radius: var(--radius-pill); font-size: 0.75rem; font-weight: 700; }
    .status-chip--on { background: var(--color-success-bg); color: var(--color-success); }
    .status-chip--off { background: var(--color-error-bg); color: var(--color-error); }
  `]
})
export class UsersAdminComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly userAdminService = inject(UserAdminService);

  protected readonly users = signal<UserSummary[]>([]);
  protected readonly creating = signal(false);
  protected readonly createErrorMessage = signal<string | null>(null);
  protected readonly tempPassword = signal<TempPasswordResponse | null>(null);

  protected readonly createForm = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    role: ['Usuario' as ApplicationRole, Validators.required]
  });

  ngOnInit(): void {
    this.reload();
  }

  createUser(): void {
    if (this.createForm.invalid || this.creating()) {
      return;
    }

    this.creating.set(true);
    this.createErrorMessage.set(null);

    this.userAdminService.create(this.createForm.getRawValue()).subscribe({
      next: response => {
        this.tempPassword.set(response);
        this.createForm.reset({ email: '', role: 'Usuario' });
        this.creating.set(false);
        this.reload();
      },
      error: (error: HttpErrorResponse) => {
        this.createErrorMessage.set(error.error?.detail ?? 'No se pudo crear el usuario.');
        this.creating.set(false);
      }
    });
  }

  toggleActive(user: UserSummary): void {
    this.userAdminService.update(user.id, { isActive: !user.isActive }).subscribe({
      next: () => this.reload(),
      error: (error: HttpErrorResponse) => alert(error.error?.detail ?? 'No se pudo actualizar el usuario.')
    });
  }

  resetPassword(user: UserSummary): void {
    this.userAdminService.resetPassword(user.id).subscribe({
      next: response => {
        this.tempPassword.set(response);
        this.reload();
      },
      error: (error: HttpErrorResponse) => alert(error.error?.detail ?? 'No se pudo restablecer la contraseña.')
    });
  }

  private reload(): void {
    this.userAdminService.getAll().subscribe(data => this.users.set(data));
  }
}
