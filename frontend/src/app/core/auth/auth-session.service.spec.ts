import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { AuthApiService } from './auth-api.service';
import { AuthResponse } from './auth.models';
import { AuthSessionService } from './auth-session.service';

describe('AuthSessionService', () => {
  let service: AuthSessionService;
  let api: jasmine.SpyObj<AuthApiService>;
  let storage: ReturnType<typeof rejectWebStorageAccess>;

  beforeEach(() => {
    api = jasmine.createSpyObj<AuthApiService>('AuthApiService', ['login', 'refresh', 'logout']);
    TestBed.configureTestingModule({ providers: [{ provide: AuthApiService, useValue: api }] });
    service = TestBed.inject(AuthSessionService);
    storage = rejectWebStorageAccess();
  });

  it('keeps the successful login session only in memory', () => {
    api.login.and.returnValue(successfulSession());

    service.login({ email: 'ada@example.com', password: 'password-for-test' }).subscribe();

    expect(service.accessToken).toBe('access-token-for-test');
    expect(service.currentUser).toEqual(sessionResponse().user);
    expect(service.isAuthenticated).toBeTrue();
    expect(storage.getItem).not.toHaveBeenCalled();
    expect(storage.setItem).not.toHaveBeenCalled();
    expect(storage.removeItem).not.toHaveBeenCalled();
    expect(storage.clear).not.toHaveBeenCalled();
  });

  it('replaces the in-memory session after a refresh', () => {
    const refreshed = { ...sessionResponse(), accessToken: 'refreshed-token-for-test' };
    api.refresh.and.returnValue(successfulSession(refreshed));

    service.refresh().subscribe();

    expect(service.accessToken).toBe('refreshed-token-for-test');
    expect(service.currentUser).toEqual(refreshed.user);
    expect(service.isAuthenticated).toBeTrue();
    expect(storage.getItem).not.toHaveBeenCalled();
    expect(storage.setItem).not.toHaveBeenCalled();
  });

  it('clears memory when logout fails', () => {
    api.login.and.returnValue(successfulSession());
    api.logout.and.returnValue(throwError(() => new Error('network unavailable')));
    service.login({ email: 'ada@example.com', password: 'password-for-test' }).subscribe();

    service.logout().subscribe({ error: () => undefined });

    expect(service.accessToken).toBeNull();
    expect(service.currentUser).toBeNull();
    expect(service.isAuthenticated).toBeFalse();
    expect(storage.removeItem).not.toHaveBeenCalled();
    expect(storage.clear).not.toHaveBeenCalled();
  });
});

function sessionResponse(): AuthResponse {
  return {
    accessToken: 'access-token-for-test',
    expiresAtUtc: '2030-01-01T00:00:00.000Z',
    user: { id: 'user-1', name: 'Ada Lovelace', email: 'ada@example.com' },
  };
}

function successfulSession(response: AuthResponse = sessionResponse()) {
  return of(response);
}

function rejectWebStorageAccess() {
  return {
    getItem: spyOn(Storage.prototype, 'getItem').and.callFake(() => {
      throw new Error('Web Storage must not be read');
    }),
    setItem: spyOn(Storage.prototype, 'setItem').and.callFake(() => {
      throw new Error('Web Storage must not be written');
    }),
    removeItem: spyOn(Storage.prototype, 'removeItem').and.callFake(() => {
      throw new Error('Web Storage must not be written');
    }),
    clear: spyOn(Storage.prototype, 'clear').and.callFake(() => {
      throw new Error('Web Storage must not be written');
    }),
  };
}
