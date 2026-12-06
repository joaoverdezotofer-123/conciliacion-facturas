import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '../auth/auth.service';

/**
 * Exige una sesión local válida (Fase 1.2). Si el usuario debe cambiar su contraseña (alta inicial o
 * restablecimiento), lo redirige siempre a esa pantalla en lugar de la solicitada (ver
 * <c>mustChangePasswordGuard</c>), salvo que ya esté navegando hacia ella.
 */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.isAuthenticated()) {
    return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
  }

  if (auth.mustChangePassword() && !state.url.startsWith('/cambiar-contrasena')) {
    return router.createUrlTree(['/cambiar-contrasena']);
  }

  return true;
};
