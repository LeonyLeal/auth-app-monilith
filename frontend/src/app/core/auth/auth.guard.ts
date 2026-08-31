import { CanActivateFn, Router } from '@angular/router';
import { catchError, map, of, tap } from 'rxjs';
import { inject } from '@angular/core';

import { AuthApiService } from './auth-api.service';
import { AuthSessionService } from './auth-session.service';

export const authGuard: CanActivateFn = () => {
  const session = inject(AuthSessionService);
  const api = inject(AuthApiService);
  const router = inject(Router);

  if (session.hasUsableAccessToken()) {
    return true;
  }

  return api.refresh().pipe(
    tap((response) => session.setSession(response)),
    map(() => true),
    catchError(() => {
      session.clearSession();
      return of(router.createUrlTree(['/login']));
    }),
  );
};
