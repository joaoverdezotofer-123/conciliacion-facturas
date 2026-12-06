import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import {
  LucideLayoutDashboard,
  LucideArrowLeftRight,
  LucideFileText,
  LucideShieldCheck,
  LucideInbox,
  LucideSettings,
  LucideUsers
} from '@lucide/angular';
import { AuthService } from '../../core/auth/auth.service';
import { LayoutUiService } from '../../core/services/layout-ui.service';
import { ApplicationRole } from '../../core/models';

type MenuIconKey = 'dashboard' | 'transactions' | 'invoices' | 'derivation' | 'audit' | 'settings' | 'users';

interface MenuItem {
  label: string;
  route?: string;
  icon: MenuIconKey;
  requiredRoles?: ApplicationRole[];
  children?: MenuItem[];
}

@Component({
  selector: 'app-sidebar',
  standalone: true,
  imports: [
    RouterLink,
    RouterLinkActive,
    LucideLayoutDashboard,
    LucideArrowLeftRight,
    LucideFileText,
    LucideShieldCheck,
    LucideInbox,
    LucideSettings,
    LucideUsers
  ],
  template: `
    @if (layoutUi.sidebarOpen()) {
      <div class="sidebar__backdrop" (click)="layoutUi.closeSidebar()" aria-hidden="true"></div>
    }
    <nav class="sidebar" [class.sidebar--open]="layoutUi.sidebarOpen()">
      <div class="sidebar__brand">
        <span class="sidebar__brand-mark">CxC</span>
        <span class="sidebar__brand-text">Trazabilidad CxC</span>
      </div>
      <ul class="sidebar__list" (click)="layoutUi.closeSidebar()">
        @for (item of menu; track item.label) {
          @if (!item.requiredRoles || auth.hasRole(...item.requiredRoles)) {
            <li class="sidebar__item">
              @if (item.route) {
                <a [routerLink]="item.route" routerLinkActive="sidebar__link--active" class="sidebar__link">
                  @switch (item.icon) {
                    @case ('dashboard') { <svg lucideLayoutDashboard class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('transactions') { <svg lucideArrowLeftRight class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('invoices') { <svg lucideFileText class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('derivation') { <svg lucideInbox class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('audit') { <svg lucideShieldCheck class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('settings') { <svg lucideSettings class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('users') { <svg lucideUsers class="sidebar__icon" aria-hidden="true"></svg> }
                  }
                  <span>{{ item.label }}</span>
                </a>
              } @else {
                <span class="sidebar__group-label">
                  @switch (item.icon) {
                    @case ('dashboard') { <svg lucideLayoutDashboard class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('transactions') { <svg lucideArrowLeftRight class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('invoices') { <svg lucideFileText class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('derivation') { <svg lucideInbox class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('audit') { <svg lucideShieldCheck class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('settings') { <svg lucideSettings class="sidebar__icon" aria-hidden="true"></svg> }
                    @case ('users') { <svg lucideUsers class="sidebar__icon" aria-hidden="true"></svg> }
                  }
                  {{ item.label }}
                </span>
              }
              @if (item.children) {
                <ul class="sidebar__sublist">
                  @for (child of item.children; track child.label) {
                    <li>
                      <a [routerLink]="child.route" routerLinkActive="sidebar__link--active" class="sidebar__sublink">
                        {{ child.label }}
                      </a>
                    </li>
                  }
                </ul>
              }
            </li>
          }
        }
      </ul>
    </nav>
  `,
  styles: [`
    .sidebar {
      width: 250px;
      background: var(--color-ink);
      padding: 1.1rem 0 1rem;
      height: 100%;
      overflow-y: auto;
      display: flex;
      flex-direction: column;
    }
    .sidebar__brand {
      display: flex;
      align-items: center;
      gap: 0.6rem;
      padding: 0 1.25rem 1.1rem;
      margin-bottom: 0.4rem;
      border-bottom: 1px solid rgba(255, 255, 255, 0.08);
    }
    .sidebar__brand-mark {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 34px;
      height: 34px;
      border-radius: var(--radius-sm);
      background: var(--color-brand-gradient);
      color: #fff;
      font-weight: 800;
      font-size: 0.8125rem;
      letter-spacing: 0.02em;
    }
    .sidebar__brand-text {
      font-size: 0.75rem;
      font-weight: 600;
      color: rgba(255, 255, 255, 0.65);
      line-height: 1.2;
    }
    .sidebar__list { list-style: none; margin: 0; padding: 0.35rem 0.6rem; flex: 1; }
    .sidebar__item { margin-bottom: 0.2rem; }
    .sidebar__link, .sidebar__group-label {
      display: flex; align-items: center; gap: 0.65rem;
      padding: 0.6rem 0.75rem; color: rgba(255, 255, 255, 0.72); font-size: 0.8125rem;
      text-decoration: none; font-weight: 500; border-radius: var(--radius-sm);
      transition: background var(--transition-fast), color var(--transition-fast);
    }
    .sidebar__link:hover { background: rgba(255, 255, 255, 0.06); color: #fff; }
    .sidebar__link--active {
      background: var(--color-brand-gradient);
      color: #fff;
      font-weight: 600;
      box-shadow: var(--shadow-sm);
    }
    .sidebar__icon { width: 17px; height: 17px; flex-shrink: 0; }
    .sidebar__sublist { list-style: none; margin: 0.15rem 0 0.3rem; padding: 0 0 0 1.9rem; }
    .sidebar__sublink {
      display: block; padding: 0.45rem 0.75rem; margin: 0.1rem 0; color: rgba(255, 255, 255, 0.55); font-size: 0.8rem;
      text-decoration: none; border-radius: var(--radius-sm); transition: background var(--transition-fast), color var(--transition-fast);
    }
    .sidebar__sublink:hover { color: #fff; background: rgba(255, 255, 255, 0.06); }
    .sidebar__sublink.sidebar__link--active { font-weight: 600; }

    .sidebar__backdrop { display: none; }

    @media (max-width: 900px) {
      .sidebar {
        position: fixed; top: 60px; left: 0; bottom: 0; z-index: 20;
        transform: translateX(-100%);
        box-shadow: var(--shadow-lg);
        transition: transform var(--transition-base);
      }
      .sidebar--open { transform: translateX(0); }
      .sidebar__backdrop {
        display: block; position: fixed; inset: 60px 0 0 0; z-index: 19;
        background: rgba(16, 24, 40, 0.45);
        animation: fade-in-up var(--transition-fast) both;
      }
    }
  `]
})
export class SidebarComponent {
  protected readonly auth = inject(AuthService);
  protected readonly layoutUi = inject(LayoutUiService);

  protected readonly menu: MenuItem[] = [
    { label: 'Dashboard', route: '/dashboard', icon: 'dashboard' },
    {
      label: 'Transacciones', icon: 'transactions',
      children: [
        { label: 'Facturas', route: '/transacciones/facturas', icon: 'invoices' }
      ]
    },
    { label: 'Bandeja de Derivación', route: '/derivacion', icon: 'derivation' },
    { label: 'Auditoría', route: '/auditoria', icon: 'audit', requiredRoles: ['Administrador', 'Auditor'] },
    {
      label: 'Administración', icon: 'settings',
      requiredRoles: ['Administrador'],
      children: [
        { label: 'Usuarios', route: '/admin/usuarios', icon: 'users' }
      ]
    }
  ];
}
