import { Component, inject } from '@angular/core';
import { LucideLogOut, LucideUser, LucideMenu } from '@lucide/angular';
import { AuthService } from '../../core/auth/auth.service';
import { LayoutUiService } from '../../core/services/layout-ui.service';

@Component({
  selector: 'app-header',
  standalone: true,
  imports: [LucideLogOut, LucideUser, LucideMenu],
  template: `
    <header class="app-header">
      <div class="app-header__title">
        <button type="button" class="app-header__menu-toggle" (click)="layoutUi.toggleSidebar()" aria-label="Abrir/cerrar menú">
          <svg lucideMenu aria-hidden="true"></svg>
        </button>
        <span class="app-header__subtitle">Trazabilidad y Conciliación de Cuentas por Cobrar</span>
      </div>
      <div class="app-header__user">
        @if (auth.currentUser(); as user) {
          <span class="app-header__avatar">
            <svg lucideUser aria-hidden="true"></svg>
          </span>
          <span class="app-header__user-info">
            <span class="app-header__user-name">{{ user.email }}</span>
            <span class="app-header__user-role">{{ user.role }}</span>
          </span>
        }
        <button type="button" class="app-header__logout" (click)="auth.logout()">
          <svg lucideLogOut aria-hidden="true"></svg>
          <span>Cerrar sesión</span>
        </button>
      </div>
    </header>
  `,
  styles: [`
    .app-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      height: 60px;
      padding: 0 1.5rem;
      background: var(--color-surface);
      border-bottom: 1px solid var(--color-border);
      box-shadow: var(--shadow-xs);
      z-index: 2;
    }
    .app-header__title { display: flex; align-items: center; gap: 0.75rem; min-width: 0; }
    .app-header__menu-toggle {
      display: none; align-items: center; justify-content: center;
      width: 34px; height: 34px; border: none; background: transparent; border-radius: var(--radius-sm);
      color: var(--color-text); cursor: pointer; flex-shrink: 0;
    }
    .app-header__menu-toggle svg { width: 20px; height: 20px; }
    .app-header__menu-toggle:hover { background: var(--color-bg-soft); }
    .app-header__subtitle {
      font-size: 0.875rem; font-weight: 600; color: var(--color-text-muted);
      overflow: hidden; text-overflow: ellipsis; white-space: nowrap;
    }
    .app-header__user { display: flex; align-items: center; gap: 0.7rem; font-size: 0.875rem; }
    .app-header__avatar {
      display: inline-flex; align-items: center; justify-content: center;
      width: 34px; height: 34px; border-radius: 50%;
      background: var(--color-brand-light); color: var(--color-brand);
    }
    .app-header__avatar svg { width: 18px; height: 18px; }
    .app-header__user-info { display: flex; flex-direction: column; line-height: 1.25; }
    .app-header__user-name { font-weight: 600; color: var(--color-ink); font-size: 0.8125rem; }
    .app-header__user-role {
      font-size: 0.6875rem; text-transform: uppercase; letter-spacing: 0.04em; color: var(--color-brand);
      font-weight: 700;
    }
    .app-header__logout {
      display: inline-flex; align-items: center; gap: 0.4rem;
      background: transparent;
      border: 1px solid var(--color-border-strong);
      color: var(--color-text);
      border-radius: var(--radius-sm);
      padding: 0.4rem 0.8rem;
      cursor: pointer;
      font-size: 0.8125rem;
      font-weight: 600;
      transition: background var(--transition-fast), border-color var(--transition-fast);
    }
    .app-header__logout svg { width: 15px; height: 15px; }
    .app-header__logout:hover { background: var(--color-error-bg); border-color: var(--color-error); color: var(--color-error); }

    @media (max-width: 900px) {
      .app-header__menu-toggle { display: inline-flex; }
      .app-header { padding: 0 1rem; }
      .app-header__subtitle { max-width: 140px; }
    }
    @media (max-width: 640px) {
      .app-header__user-info { display: none; }
      .app-header__logout span { display: none; }
      .app-header__subtitle { max-width: 90px; font-size: 0.75rem; }
    }
  `]
})
export class HeaderComponent {
  protected readonly auth = inject(AuthService);
  protected readonly layoutUi = inject(LayoutUiService);
}
