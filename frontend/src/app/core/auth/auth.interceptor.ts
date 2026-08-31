import {
  HttpContextToken,
  HttpErrorResponse,
  HttpInterceptorFn,
  HttpRequest,
} from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, shareReplay, switchMap, tap, throwError } from 'rxjs';

import { AuthApiService } from './auth-api.service';
import { AuthResponse } from './auth.models';
import { AuthSessionService } from './auth-session.service';

const RETRIED_AFTER_REFRESH = new HttpContextToken<boolean>(() => false);
const AUTH_ENDPOINTS = new Set([
  '/api/auth/login',
  '/api/auth/register',
  '/api/auth/refresh',
  '/api/auth/logout',
]);

let refreshInFlight: Observable<AuthResponse> | null = null;

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(AuthSessionService);
  const api = inject(AuthApiService);
  const router = inject(Router, { optional: true });

  if (!isRelativeApiRequest(request.url) || isAuthenticationEndpoint(request.url)) {
    return next(request);
  }

  return next(withBearerToken(request, session.accessToken)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }

      if (isInvalidCredentialsError(error)) {
        return throwError(() => error);
      }

      if (request.context.get(RETRIED_AFTER_REFRESH)) {
        session.clearSession();
        return throwError(() => error);
      }

      return refreshOnce(api, session, router).pipe(
        switchMap(() => next(withBearerToken(
          request.clone({ context: request.context.set(RETRIED_AFTER_REFRESH, true) }),
          session.accessToken,
        )).pipe(
          catchError((retryError: unknown) => {
            if (retryError instanceof HttpErrorResponse && retryError.status === 401) {
              session.clearSession();
            }

            return throwError(() => retryError);
          }),
        )),
      );
    }),
  );
};

function refreshOnce(
  api: AuthApiService,
  session: AuthSessionService,
  router: Router | null,
): Observable<AuthResponse> {
  if (!refreshInFlight) {
    refreshInFlight = api.refresh().pipe(
      tap((response) => session.setSession(response)),
      catchError((error: unknown) => {
        session.clearSession();
        void router?.navigate(['/login']);
        return throwError(() => error);
      }),
      finalize(() => (refreshInFlight = null)),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
  }

  return refreshInFlight;
}

function withBearerToken(request: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
}

function isAuthenticationEndpoint(url: string): boolean {
  const path = url.split(/[?#]/, 1)[0];
  return AUTH_ENDPOINTS.has(path);
}

function isRelativeApiRequest(url: string): boolean {
  return url.startsWith('/api/');
}

function isInvalidCredentialsError(error: HttpErrorResponse): boolean {
  const response = error.error;
  return typeof response === 'object'
    && response !== null
    && (response as { code?: unknown }).code === 'invalid_credentials';
}
