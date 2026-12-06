import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  ChangePasswordRequest,
  CurrentUser,
  LoginRequest,
  LoginResponse
} from '../models';

const SESSION_STORAGE_KEY = 'tesis.auth.session';

/** Estado de sesión persistido en sessionStorage (se pierde al cerrar la pestaña/navegador). */
interface StoredSession {
  accessToken: string;
  expiresAtUtc: string;
  email: string;
  role: CurrentUser['role'];
  mustChangePassword: boolean;
}

/**
 * Autenticación local por rol (Fase 1.2). Reemplaza el esquema simulado de Microsoft Entra ID de la
 * Fase 1.1 (evaluado y descartado para el piloto. El token JWT se guarda en
 * sessionStorage (no localStorage) para reducir la ventana de persistencia ante un eventual XSS.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly baseUrl = `${environment.apiBaseUrl}/auth`;

  private readonly session = signal<StoredSession | null>(this.readStoredSession());

  readonly isAuthenticated = computed(() => this.session() !== null && !this.isExpired(this.session()));
  readonly currentUser = computed<CurrentUser | null>(() => {
    const session = this.session();
    if (!session) {
      return null;
    }
    return {
      id: '', // no se necesita en el frontend; el backend lo obtiene del propio token en cada solicitud.
      email: session.email,
      role: session.role,
      mustChangePassword: session.mustChangePassword
    };
  });
  readonly mustChangePassword = computed(() => this.session()?.mustChangePassword ?? false);

  async login(request: LoginRequest): Promise<LoginResponse> {
    const response = await firstValueFrom(this.http.post<LoginResponse>(`${this.baseUrl}/login`, request));
    this.persistSession(response);
    return response;
  }

  async changePassword(request: ChangePasswordRequest): Promise<void> {
    await firstValueFrom(this.http.post<void>(`${this.baseUrl}/change-password`, request));
    // El token vigente lleva la marca "pwd_reset_required", que el backend lee del propio token: si se
    // conserva, todos los endpoints de datos (dashboard, facturas, bandeja) responden 403 aunque la
    // contraseña ya se haya cambiado. Por eso se inicia sesión de nuevo con la contraseña nueva para
    // obtener un token sin esa marca.
    const session = this.session();
    if (session) {
      try {
        await this.login({ email: session.email, password: request.newPassword });
      } catch {
        // Si no se pudo renovar el token, se cierra la sesión para que el usuario ingrese de nuevo.
        this.logout();
      }
    }
  }

  logout(): void {
    this.session.set(null);
    sessionStorage.removeItem(SESSION_STORAGE_KEY);
    this.router.navigateByUrl('/login');
  }

  getAccessToken(): string | null {
    const session = this.session();
    return session && !this.isExpired(session) ? session.accessToken : null;
  }

  hasRole(...roles: CurrentUser['role'][]): boolean {
    const role = this.currentUser()?.role;
    return !!role && roles.includes(role);
  }

  private persistSession(response: LoginResponse): void {
    const session: StoredSession = {
      accessToken: response.accessToken,
      expiresAtUtc: response.expiresAtUtc,
      email: response.email,
      role: response.role,
      mustChangePassword: response.mustChangePassword
    };
    this.session.set(session);
    this.writeStoredSession(session);
  }

  private isExpired(session: StoredSession | null): boolean {
    return !session || new Date(session.expiresAtUtc).getTime() <= Date.now();
  }

  private readStoredSession(): StoredSession | null {
    const raw = sessionStorage.getItem(SESSION_STORAGE_KEY);
    if (!raw) {
      return null;
    }
    try {
      return JSON.parse(raw) as StoredSession;
    } catch {
      sessionStorage.removeItem(SESSION_STORAGE_KEY);
      return null;
    }
  }

  private writeStoredSession(session: StoredSession): void {
    sessionStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(session));
  }
}
