import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '../auth/auth.service';
import { ApplicationRole } from '../models';

/**
 * Restringe una ruta a uno o más roles de aplicación (Administrador, Usuario, Auditor). Se configura
 * en el arreglo de rutas mediante <c>data: { roles: [...] }</c>. Si el usuario autenticado no tiene
 * ninguno de los roles permitidos, se le redirige al dashboard.
 */
export const roleGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  const allowedRoles = (route.data['roles'] as ApplicationRole[] | undefined) ?? [];
  if (allowedRoles.length === 0 || auth.hasRole(...allowedRoles)) {
    return true;
  }

  return router.createUrlTree(['/dashboard']);
};
