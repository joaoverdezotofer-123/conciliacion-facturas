export type ApplicationRole = 'Administrador' | 'Usuario' | 'Auditor';

export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  accessToken: string;
  expiresAtUtc: string;
  email: string;
  role: ApplicationRole;
  mustChangePassword: boolean;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmNewPassword: string;
}

export interface CurrentUser {
  id: string;
  email: string;
  role: ApplicationRole;
  mustChangePassword: boolean;
}

export interface UserSummary {
  id: string;
  email: string;
  role: ApplicationRole;
  isActive: boolean;
  mustChangePassword: boolean;
  createdAtUtc: string;
  lastLoginAtUtc?: string;
}

export interface CreateUserRequest {
  email: string;
  role: ApplicationRole;
}

export interface UpdateUserRequest {
  role?: ApplicationRole;
  isActive?: boolean;
}

/**
 * Contraseña temporal devuelta UNA sola vez al crear un usuario o restablecer su contraseña.
 * El administrador debe comunicarla al usuario por un canal seguro fuera de la aplicación.
 */
export interface TempPasswordResponse {
  userId: string;
  email: string;
  temporaryPassword: string;
}
