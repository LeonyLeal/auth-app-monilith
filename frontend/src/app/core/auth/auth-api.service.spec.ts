import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AuthApiService } from './auth-api.service';
import { AuthResponse } from './auth.models';

describe('AuthApiService', () => {
  let api: AuthApiService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    api = TestBed.inject(AuthApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('posts only email and password to the login endpoint', () => {
    const credentials = { email: 'ada@example.com', password: 'password-for-test' };
    let result: AuthResponse | undefined;

    api.login(credentials).subscribe((response) => (result = response));

    const request = httpTesting.expectOne('/api/auth/login');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(credentials);
    request.flush(sessionResponse());
    expect(result).toEqual(sessionResponse());
  });

  it('posts no token body to the refresh endpoint', () => {
    api.refresh().subscribe();

    const request = httpTesting.expectOne('/api/auth/refresh');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush(sessionResponse());
  });

  it('posts to the logout endpoint', () => {
    api.logout().subscribe();

    const request = httpTesting.expectOne('/api/auth/logout');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush(null);
  });

  it('gets the minimal current user from the me endpoint', () => {
    let result: AuthResponse['user'] | undefined;

    api.me().subscribe((user) => (result = user));

    const request = httpTesting.expectOne('/api/auth/me');
    expect(request.request.method).toBe('GET');
    request.flush(sessionResponse().user);
    expect(result).toEqual({ id: 'user-1', name: 'Ada Lovelace', email: 'ada@example.com' });
  });
});

function sessionResponse(): AuthResponse {
  return {
    accessToken: 'access-token-for-test',
    expiresAtUtc: '2030-01-01T00:00:00.000Z',
    user: { id: 'user-1', name: 'Ada Lovelace', email: 'ada@example.com' },
  };
}
