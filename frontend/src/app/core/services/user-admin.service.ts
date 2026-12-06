import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CreateUserRequest, TempPasswordResponse, UpdateUserRequest, UserSummary } from '../models';

/** Administración de usuarios del módulo (solo Administrador, ver política "Administracion" en el backend). */
@Injectable({ providedIn: 'root' })
export class UserAdminService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/admin/users`;

  getAll(): Observable<UserSummary[]> {
    return this.http.get<UserSummary[]>(this.baseUrl);
  }

  create(request: CreateUserRequest): Observable<TempPasswordResponse> {
    return this.http.post<TempPasswordResponse>(this.baseUrl, request);
  }

  update(id: string, request: UpdateUserRequest): Observable<void> {
    return this.http.patch<void>(`${this.baseUrl}/${id}`, request);
  }

  resetPassword(id: string): Observable<TempPasswordResponse> {
    return this.http.post<TempPasswordResponse>(`${this.baseUrl}/${id}/reset-password`, {});
  }
}
