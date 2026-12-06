import { Routes } from '@angular/router';
import { MainLayoutComponent } from './layout/main-layout/main-layout.component';
import { authGuard } from './core/guards/auth.guard';
import { roleGuard } from './core/guards/role.guard';
import { guestGuard } from './core/guards/guest.guard';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login/login.component').then(m => m.LoginComponent)
  },
  {
    path: '',
    component: MainLayoutComponent,
    canActivate: [authGuard],
    canActivateChild: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'cambiar-contrasena',
        loadComponent: () =>
          import('./features/auth/change-password/change-password.component').then(m => m.ChangePasswordComponent)
      },
      {
        path: 'dashboard',
        loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent)
      },
      {
        path: 'transacciones/facturas',
        children: [
          {
            path: '',
            loadComponent: () =>
              import('./features/invoices/invoice-search/invoice-search.component').then(
                m => m.InvoiceSearchComponent
              )
          },
          {
            path: 'detalle/:legacySystemCode/:businessUnitCode/:documentNumber',
            loadComponent: () =>
              import('./features/invoices/invoice-detail/invoice-detail.component').then(
                m => m.InvoiceDetailComponent
              )
          }
        ]
      },
      {
        path: 'derivacion',
        loadComponent: () =>
          import('./features/derivation-queue/derivation-queue.component').then(m => m.DerivationQueueComponent)
      },
      {
        path: 'auditoria',
        canActivate: [roleGuard],
        data: { roles: ['Administrador', 'Auditor'] },
        loadComponent: () => import('./features/audit/audit.component').then(m => m.AuditComponent)
      },
      {
        path: 'admin/usuarios',
        canActivate: [roleGuard],
        data: { roles: ['Administrador'] },
        loadComponent: () =>
          import('./features/admin/users/users-admin.component').then(m => m.UsersAdminComponent)
      }
    ]
  },
  { path: '**', redirectTo: 'dashboard' }
];
