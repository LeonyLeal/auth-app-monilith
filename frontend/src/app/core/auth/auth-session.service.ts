import { Injectable, inject } from '@angular/core';
import { Observable, finalize, tap } from 'rxjs';

import { AuthApiService } from './auth-api.service';
import { AuthResponse, AuthUser, LoginRequest } from './auth.models';

@Injectable({ providedIn: 'root' })
export class AuthSessionService {
  private readonly api = inject(AuthApiService);
  private token: string | null = null;
  private expiresAtUtc: string | null = null;
  private user: AuthUser | null = null;

  public get accessToken(): string | null {
    return this.hasUsableAccessToken() ? this.token : null;
  }

  public set accessToken(token: string | null) {
    this.token = token;
  }

  public get currentUser(): AuthUser | null {
    return this.user;
  }

  public get isAuthenticated(): boolean {
    return this.hasUsableAccessToken();
  }

  public setSession(response: AuthResponse): void {
    this.token = response.accessToken;
    this.expiresAtUtc = response.expiresAtUtc;
    this.user = response.user;
  }

  public updateUser(user: AuthUser): void {
    this.user = user;
  }

  public clearSession(): void {
    this.token = null;
    this.expiresAtUtc = null;
    this.user = null;
  }

  public hasUsableAccessToken(): boolean {
    if (!this.token || !this.expiresAtUtc) {
      return false;
    }

    const expiresAt = Date.parse(this.expiresAtUtc);
    return Number.isFinite(expiresAt) && expiresAt > Date.now();
  }

  public login(request: LoginRequest): Observable<AuthResponse> {
    return this.api.login(request).pipe(tap((response) => this.setSession(response)));
  }

  public refresh(): Observable<AuthResponse> {
    return this.api.refresh().pipe(tap((response) => this.setSession(response)));
  }

  public logout(): Observable<void> {
    this.clearSession();
    return this.api.logout().pipe(finalize(() => this.clearSession()));
  }
}
