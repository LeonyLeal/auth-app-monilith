import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { Subject, throwError } from 'rxjs';

import { AuthApiService } from './auth-api.service';
import { authInterceptor } from './auth.interceptor';
import { AuthSessionService } from './auth-session.service';

describe('authInterceptor', () => {
  let http: HttpClient;
  let httpTesting: HttpTestingController;
  let session: jasmine.SpyObj<AuthSessionService>;
  let api: jasmine.SpyObj<AuthApiService>;
  let router: jasmine.SpyObj<Router>;

  beforeEach(() => {
    session = jasmine.createSpyObj<AuthSessionService>('AuthSessionService', [
      'clearSession',
      'setSession',
    ], { accessToken: 'access-token-for-test' });
    Object.defineProperty(session, 'accessToken', {
      configurable: true,
      enumerable: true,
      writable: true,
      value: 'access-token-for-test',
    });
    api = jasmine.createSpyObj<AuthApiService>('AuthApiService', ['refresh']);
    router = jasmine.createSpyObj<Router>('Router', ['navigate']);
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthSessionService, useValue: session },
        { provide: AuthApiService, useValue: api },
        { provide: Router, useValue: router },
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('adds a Bearer token only to a protected API request when memory has one', () => {
    http.get('/api/auth/me').subscribe();

    expect(httpTesting.expectOne('/api/auth/me').request.headers.get('Authorization')).toBe(
      'Bearer access-token-for-test',
    );
  });

  it('does not add a Bearer token or refresh before a tokenless protected request gets a 401', () => {
    session.accessToken = null;

    http.get('/api/protected').subscribe();

    const request = httpTesting.expectOne('/api/protected');
    expect(request.request.headers.has('Authorization')).toBeFalse();
    expect(api.refresh).not.toHaveBeenCalled();
    request.flush({ ok: true });
  });

  it('does not attach a Bearer token to authentication endpoints', () => {
    ['/api/auth/login', '/api/auth/register', '/api/auth/refresh', '/api/auth/logout'].forEach((url) => {
      http.post(url, null).subscribe();
      expect(httpTesting.expectOne(url).request.headers.has('Authorization')).toBeFalse();
    });
  });

  it('does not attach a Bearer token or refresh external URLs', () => {
    http.get('https://telemetry.example.test/events').subscribe();

    const request = httpTesting.expectOne('https://telemetry.example.test/events');
    expect(request.request.headers.has('Authorization')).toBeFalse();
    expect(api.refresh).not.toHaveBeenCalled();
    request.flush({ ok: true });
  });

  it('shares one refresh, retries each concurrent 401 request once, and does not recurse', () => {
    const outcomes: unknown[] = [];
    const refresh = new Subject<{ accessToken: string; expiresAtUtc: string; user: { id: string; name: string; email: string } }>();
    api.refresh.and.returnValue(refresh.asObservable());
    http.get('/api/one').subscribe({ next: (value) => outcomes.push(value), error: (error) => outcomes.push(error) });
    http.get('/api/two').subscribe({ next: (value) => outcomes.push(value), error: (error) => outcomes.push(error) });

    const first = httpTesting.expectOne('/api/one');
    const second = httpTesting.expectOne('/api/two');
    first.flush(null, { status: 401, statusText: 'Unauthorized' });
    second.flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(api.refresh).toHaveBeenCalledTimes(1);
    refresh.next(sessionResponse());
    refresh.complete();

    const retries = httpTesting.match((request) => request.url === '/api/one' || request.url === '/api/two');
    expect(retries.length).toBe(2);
    retries.forEach((request) => request.flush({ ok: true }));
    expect(session.setSession).toHaveBeenCalledWith(sessionResponse());
    expect(outcomes).toEqual([{ ok: true }, { ok: true }]);
  });

  it('clears memory and rethrows when the single refresh fails', () => {
    let result: unknown;
    api.refresh.and.returnValue(throwError(() => new Error('invalid session')));
    http.get('/api/protected').subscribe({ error: (error) => (result = error) });
    httpTesting.expectOne('/api/protected').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(session.clearSession).toHaveBeenCalledTimes(1);
    expect(router.navigate).toHaveBeenCalledWith(['/login']);
    expect(result).toEqual(jasmine.any(Error));
  });

  it('errors when the retried protected request returns 401 without a third request or refresh', () => {
    const refresh = new Subject<ReturnType<typeof sessionResponse>>();
    let result: unknown;
    api.refresh.and.returnValue(refresh.asObservable());

    http.get('/api/protected').subscribe({ error: (error) => (result = error) });
    httpTesting.expectOne('/api/protected').flush(null, {
      status: 401,
      statusText: 'Unauthorized',
    });

    expect(api.refresh).toHaveBeenCalledTimes(1);
    refresh.next(sessionResponse());
    refresh.complete();

    const retry = httpTesting.expectOne('/api/protected');
    retry.flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(result).toEqual(jasmine.any(HttpErrorResponse));
    expect(session.clearSession).toHaveBeenCalledTimes(1);
    expect(api.refresh).toHaveBeenCalledTimes(1);
    expect(httpTesting.match('/api/protected')).toHaveSize(0);
  });

  it('rethrows a profile invalid_credentials 401 without refresh, retry, session clear, or navigation', () => {
    let result: unknown;
    api.refresh.and.returnValue(throwError(() => new Error('refresh must not run')));

    http.get('/api/users/me').subscribe({ error: (error) => (result = error) });
    const request = httpTesting.expectOne('/api/users/me');
    const response = { code: 'invalid_credentials' };
    request.flush(response, { status: 401, statusText: 'Unauthorized' });

    expect(result).toEqual(jasmine.any(HttpErrorResponse));
    expect((result as HttpErrorResponse).error).toEqual(response);
    expect(api.refresh).not.toHaveBeenCalled();
    expect(session.clearSession).not.toHaveBeenCalled();
    expect(router.navigate).not.toHaveBeenCalled();
    expect(httpTesting.match('/api/users/me')).toHaveSize(0);
  });
});

function sessionResponse() {
  return {
    accessToken: 'refreshed-token-for-test',
    expiresAtUtc: '2030-01-01T00:00:00.000Z',
    user: { id: 'user-1', name: 'Ada Lovelace', email: 'ada@example.com' },
  };
}
