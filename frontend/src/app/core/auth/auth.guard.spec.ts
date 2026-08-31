import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';
import { Observable, firstValueFrom, isObservable, of, throwError } from 'rxjs';

import { AuthApiService } from './auth-api.service';
import { authGuard } from './auth.guard';
import { AuthSessionService } from './auth-session.service';
import { routes } from '../../app.routes';

describe('authGuard', () => {
  let api: jasmine.SpyObj<AuthApiService>;
  let session: jasmine.SpyObj<AuthSessionService>;
  let router: Router;

  beforeEach(() => {
    api = jasmine.createSpyObj<AuthApiService>('AuthApiService', ['refresh']);
    session = jasmine.createSpyObj<AuthSessionService>('AuthSessionService', [
      'hasUsableAccessToken',
      'setSession',
      'clearSession',
    ]);
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        { provide: AuthApiService, useValue: api },
        { provide: AuthSessionService, useValue: session },
      ],
    });
    router = TestBed.inject(Router);
  });

  it('does not refresh while the actual public register route initializes', async () => {
    await router.navigateByUrl('/register');

    expect(api.refresh).not.toHaveBeenCalled();
    expect(router.url).toBe('/register');
  });

  it('allows a protected navigation from a usable memory token without refresh', async () => {
    session.hasUsableAccessToken.and.returnValue(true);
    let result: unknown;

    result = await resolveGuard();

    expect(result).toBeTrue();
    expect(api.refresh).not.toHaveBeenCalled();
  });

  it('performs one lazy refresh for a protected navigation with no memory token', async () => {
    session.hasUsableAccessToken.and.returnValue(false);
    api.refresh.and.returnValue(of(sessionResponse()));
    let result: unknown;

    result = await resolveGuard();

    expect(api.refresh).toHaveBeenCalledTimes(1);
    expect(session.setSession).toHaveBeenCalledWith(sessionResponse());
    expect(result).toBeTrue();
  });

  it('redirects to login and clears memory when lazy refresh fails', async () => {
    session.hasUsableAccessToken.and.returnValue(false);
    api.refresh.and.returnValue(throwError(() => new Error('invalid session')));
    const expectedTree = router.createUrlTree(['/login']);
    let result: unknown;

    result = await resolveGuard();

    expect(session.clearSession).toHaveBeenCalledTimes(1);
    expect(result).toEqual(expectedTree);
  });
});

function sessionResponse() {
  return {
    accessToken: 'access-token-for-test',
    expiresAtUtc: '2030-01-01T00:00:00.000Z',
    user: { id: 'user-1', name: 'Ada Lovelace', email: 'ada@example.com' },
  };
}

function resolveGuard(): Promise<boolean | UrlTree> {
  const result = TestBed.runInInjectionContext(() => authGuard({} as never, {} as never));
  return isObservable(result)
    ? firstValueFrom(result as Observable<boolean | UrlTree>)
    : Promise.resolve(result as boolean | UrlTree);
}
