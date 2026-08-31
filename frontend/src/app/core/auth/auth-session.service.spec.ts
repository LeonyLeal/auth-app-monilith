import { TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';

import { AuthApiService } from './auth-api.service';
import { AuthResponse } from './auth.models';
import { AuthSessionService } from './auth-session.service';

describe('AuthSessionService', () => {
  let service: AuthSessionService;
  let api: jasmine.SpyObj<AuthApiService>;
  let storage: ReturnType<typeof rejectWebStorageAccess>;

  beforeEach(() => {
    storage = rejectWebStorageAccess();
    api = jasmine.createSpyObj<AuthApiService>('AuthApiService', ['login', 'refresh', 'logout']);
    TestBed.configureTestingModule({ providers: [{ provide: AuthApiService, useValue: api }] });
    service = TestBed.inject(AuthSessionService);
  });

  afterEach(() => {
    storage.restore();
    TestBed.resetTestingModule();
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

  it('updates the in-memory user while preserving the access token and authentication state', () => {
    service.setSession({
      accessToken: 'token-a',
      expiresAtUtc: '2099-01-01T00:00:00.000Z',
      user: { id: 'user-1', name: 'Ada', email: 'ada@example.com' },
    });

    service.updateUser({ id: 'user-1', name: 'Ada Lovelace', email: 'ada.lovelace@example.com' });

    expect(service.currentUser).toEqual({
      id: 'user-1',
      name: 'Ada Lovelace',
      email: 'ada.lovelace@example.com',
    });
    expect(service.accessToken).toBe('token-a');
    expect(service.isAuthenticated).toBeTrue();
    expect(storage.getItem).not.toHaveBeenCalled();
    expect(storage.setItem).not.toHaveBeenCalled();
    expect(storage.removeItem).not.toHaveBeenCalled();
    expect(storage.clear).not.toHaveBeenCalled();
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

  it('clears memory before a pending logout request completes', () => {
    const logout = new Subject<void>();
    api.login.and.returnValue(successfulSession());
    api.logout.and.returnValue(logout.asObservable());
    service.login({ email: 'ada@example.com', password: 'password-for-test' }).subscribe();

    service.logout().subscribe();

    expect(service.accessToken).toBeNull();
    expect(service.currentUser).toBeNull();
    expect(service.isAuthenticated).toBeFalse();
    logout.complete();
  });

  it('treats an unexpired session as usable at a deterministic current time', () => {
    jasmine.clock().install();
    jasmine.clock().mockDate(new Date('2030-01-01T00:00:00.000Z'));
    service.setSession({ ...sessionResponse(), expiresAtUtc: '2030-01-01T00:05:00.000Z' });

    expect(service.hasUsableAccessToken()).toBeTrue();

    jasmine.clock().uninstall();
  });

  it('treats an expired session as unusable at a deterministic current time', () => {
    jasmine.clock().install();
    jasmine.clock().mockDate(new Date('2030-01-01T00:00:00.000Z'));
    service.setSession({ ...sessionResponse(), expiresAtUtc: '2029-12-31T23:59:59.000Z' });

    expect(service.hasUsableAccessToken()).toBeFalse();

    jasmine.clock().uninstall();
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
  const descriptors = {
    localStorage: Object.getOwnPropertyDescriptor(window, 'localStorage'),
    sessionStorage: Object.getOwnPropertyDescriptor(window, 'sessionStorage'),
  };

  Object.defineProperty(window, 'localStorage', {
    configurable: true,
    get: () => {
      throw new Error('localStorage must not be accessed');
    },
  });
  Object.defineProperty(window, 'sessionStorage', {
    configurable: true,
    get: () => {
      throw new Error('sessionStorage must not be accessed');
    },
  });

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
    restore: () => {
      for (const [property, descriptor] of Object.entries(descriptors)) {
        if (descriptor) {
          Object.defineProperty(window, property, descriptor);
        } else {
          delete (window as unknown as Record<string, unknown>)[property];
        }
      }
    },
  };
}
